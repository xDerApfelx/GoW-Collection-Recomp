"""Tests for setup.py with small made-up discs: python -m unittest discover tests"""
import contextlib, hashlib, io, json, os, struct, sys, tempfile, time, unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import setup


def sfo(disc, title='God of War\u00ae Collection'):
    values = {b'TITLE': title.encode(), b'TITLE_ID': disc.encode(), b'VERSION': b'01.00'}
    keys = b''.join(k + b'\0' for k in values)
    entries, data = b'', b''
    for k, v in values.items():
        entries += struct.pack('<HHIII', keys.index(k + b'\0'), 0x204, len(v) + 1, 64, len(data))
        data += v.ljust(64, b'\0')
    at = 20 + len(entries)
    return b'\0PSF' + struct.pack('<4I', 0x101, at, at + len(keys), len(values)) + entries + keys + data


def iso(files, joliet=True, split=None):
    """An ISO image of {path: bytes}. split: this file is written in two parts, as files over 4 GB are."""
    S, out, tree = setup.SECTOR, bytearray(20 * setup.SECTOR), {}
    for name, d in files.items():
        *dirs, f = name.split('/')
        at = tree
        for x in dirs:
            at = at.setdefault(x, {})
        at[f] = d

    def put(d):
        at = len(out) // S
        out.extend(d + bytes(-len(d) % S))
        return at

    def record(name, at, size, flags):
        r = struct.pack('<BBI4xI4x7xB6x', 0, 0, at, size, flags) + bytes([len(name)]) + name
        r += bytes(len(r) % 2)
        return bytes([len(r)]) + r[1:]

    def folder(t, path=''):
        d = b''
        for r in [record(b'\0', 0, 0, 2), record(b'\1', 0, 0, 2)]:
            d += r
        for name, x in t.items():
            n = name.encode('utf-16-be') if joliet else name.encode()
            if isinstance(x, dict):
                rs = [record(n, *folder(x, path + name + '/'), 2)]
            else:
                n += ';1'.encode('utf-16-be') if joliet else b';1'
                half = S if path + name == split else len(x)
                rs = [record(n, put(x[:half]), half, 0x80 if half < len(x) else 0)]
                if half < len(x):
                    put(b'gap')
                    rs.append(record(n, put(x[half:]), len(x) - half, 0))
            for r in rs:
                if len(d) % S + len(r) > S:   # a record never crosses a sector
                    d += bytes(-len(d) % S)
                d += r
        d += bytes(-len(d) % S)
        return put(d), len(d)

    root = record(b'\0', *folder(tree), 2)
    for i, kind in enumerate((1, 2, 255) if joliet else (1, 255)):
        v = bytearray(S)
        v[:7] = bytes([kind]) + b'CD001\1'
        if kind == 2:
            v[88:91] = b'%/E'
        if kind != 255:
            v[156:190] = root if kind == 2 or not joliet else record(b'\0', 19, 0, 2)
        out[(16 + i) * S:(17 + i) * S] = v
    return bytes(out)


SELF = b'SCE\0' + bytes(5000)
DISC = {'PS3_DISC.SFB': b'x', 'PS3_GAME/PARAM.SFO': sfo('BCES00791'), 'PS3_GAME/USRDIR/GOW1.self': SELF, 'PS3_GAME/USRDIR/GOW2.self': SELF,
        'PS3_GAME/USRDIR/data/Big.psarc': bytes(range(256)) * 40, **{f'PS3_GAME/USRDIR/many/File_{i:03}.txt': b'%d' % i for i in range(200)}}


class Setup(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.dir = Path(tmp.name)
        for name, value in (('WORK', self.dir / 'work'), ('GAMES', {k: dict(v) for k, v in setup.GAMES.items()}), ('app_keys', setup.app_keys)):
            self.addCleanup(setattr, setup, name, getattr(setup, name))
            setattr(setup, name, value)
        quiet = contextlib.redirect_stdout(io.StringIO())
        quiet.__enter__()
        self.addCleanup(quiet.__exit__, None, None, None)

    def image(self, files, **how):
        (self.dir / 'game.iso').write_bytes(iso(files, **how))
        return self.dir / 'game.iso'

    def disc(self, files=DISC, name='disc'):
        for n, d in files.items():
            p = self.dir / name / n
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_bytes(d)
        return self.dir / name

    def refused(self, path, *words):
        with self.assertRaises(setup.SetupError) as e:
            setup.take(path)
        for w in words:
            self.assertIn(w, str(e.exception))

    def check_unpacked(self):
        for n, d in DISC.items():
            if n.startswith('PS3_GAME/'):
                self.assertEqual((setup.WORK / 'disc/BCES00791' / n).read_bytes(), d, n)

    def test_iso(self):
        for joliet in (True, False):
            for split in (None, 'PS3_GAME/USRDIR/data/Big.psarc'):
                with self.subTest(joliet=joliet, split=split):
                    setup.WORK = self.dir / f'work{joliet}{bool(split)}'
                    self.assertEqual(setup.take(self.image(DISC, joliet=joliet, split=split)), 'BCES00791')
                    self.check_unpacked()

    def test_folders(self):
        disc = self.disc()
        for choice in (disc, disc / 'PS3_GAME', disc / 'PS3_GAME/USRDIR', disc.parent / 'disc'):
            self.assertEqual(setup.take(choice), 'BCES00791')
            self.check_unpacked()
        setup.take(self.disc(name='second'))   # another copy replaces the link, not the files it pointed to
        self.assertTrue((disc / 'PS3_GAME/PARAM.SFO').exists())

    def test_folder_around_the_disc(self):
        self.disc(name='outer/God of War')
        self.assertEqual(setup.take(self.dir / 'outer'), 'BCES00791')

    def test_folder_with_several_games(self):
        self.disc(name='all/one')
        self.disc(name='all/two')
        self.refused(self.dir / 'all', '2 games')

    def test_refusals(self):
        self.refused(self.dir / 'nothing', 'Not found')
        self.refused(self.disc({'readme.txt': b'x'}, 'empty'), 'no PS3_GAME')
        self.refused(self.image({**DISC, 'PS3_GAME/PARAM.SFO': sfo('BCES01741', 'God of War: Ascension (EU)')}), 'God of War: Ascension (EU) (BCES01741', 'needs God of War Collection')
        self.refused(self.image({**DISC, 'PS3_GAME/PARAM.SFO': b'\x9a' * 200}), 'decrypted')
        self.refused(self.image({**DISC, 'PS3_GAME/USRDIR/GOW2.self': b'\x9a' * 5000}), 'still encrypted')
        updated = b'SCE\0' + bytes(0x24) + struct.pack('>Q', 0x70) + bytes(0x40) + struct.pack('>QII', 0, 0, 8) + bytes(5000)
        self.refused(self.image({**DISC, 'PS3_GAME/USRDIR/GOW2.self': updated}), 'update is mixed', 'GOW2.self')
        (self.dir / 'other.iso').write_bytes(os.urandom(100000))
        self.refused(self.dir / 'other.iso', 'not an ISO')

    def test_cut_off_iso(self):
        whole = iso({'PS3_GAME/0': b'end' * 3000, **DISC})
        cut = self.dir / 'cut.iso'
        for at in (whole.index(b'endend') + 50, len(whole) - setup.SECTOR, 17 * setup.SECTOR + 5):
            cut.write_bytes(whole[:at])
            self.refused(cut)
            self.assertFalse((setup.WORK / 'disc/BCES00791/complete').exists())
        setup.take(self.disc())   # a folder takes the place of a half-unpacked ISO
        self.check_unpacked()

    def test_decrypted_by_hand(self):
        program = b'\x7fELF' + bytes(100)
        setup.GAMES['gow1']['sha256'] = hashlib.sha256(program).hexdigest()
        setup.take(self.disc())
        setup.app_keys = lambda revision: []
        with self.assertRaises(setup.SetupError) as e:   # not a program these keys open
            setup.decrypt('gow1')
        self.assertIn('changed program', str(e.exception))
        self.assertEqual([p.name for p in setup.WORK.iterdir() if p.is_file() and p.suffix == '.txt'], [])
        (self.dir / 'disc/PS3_GAME/USRDIR/GOW1.elf').write_bytes(program)
        setup.decrypt('gow1')
        self.assertEqual((setup.WORK / 'elf/BCES00791_GOW1.elf').read_bytes(), program)

    def test_other_edition(self):
        """Another edition may be tried. It is built if its programs are the same, otherwise the message says what to report."""
        disc = self.disc({**DISC, 'PS3_GAME/PARAM.SFO': sfo('BCUS98229', 'God of War\u00ae \u30b3\u30ec\u30af\u30b7\u30e7\u30f3')}, 'us')
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(setup.take(disc), 'BCES00791')
        self.assertIn('BCUS98229, version 01.00) has never been tested', out.getvalue())
        setup.app_keys = lambda revision: []
        with self.assertRaises(setup.SetupError) as e:
            setup.decrypt('gow1')
        for w in ('BCUS98229', 'GOW1.self ' + hashlib.sha256(SELF).hexdigest()[:16], 'report'):
            self.assertIn(w, str(e.exception))
        (disc / 'PS3_GAME/USRDIR/GOW1.self').write_bytes(b'\x7fELF same')
        setup.GAMES['gow1']['sha256'] = hashlib.sha256(b'\x7fELF same').hexdigest()
        setup.decrypt('gow1')

    def test_progress(self):
        """The bar moves while the few large files compile, never goes back and names what is being done."""
        now = [0.0]
        w = setup.Work(3, lambda: now[0])
        w.line('> ppu_lifter.py')
        self.assertIn('C++', w.detail)
        w = setup.Work(3, lambda: now[0])
        w.line('jobs 2')
        for n in range(1, 21):
            w.line(f'[{n}/24] Building C object CMakeFiles/gow1.dir/a_{n}.c.obj')
        self.assertIn('largest files: 0 of 3', w.detail)
        seen = [w.share]
        for n in range(21, 24):
            for _ in range(40):
                now[0] += 1
                w.tick()
                seen.append(w.share)
            w.line(f'[{n}/24] Building CXX object CMakeFiles/gow1.dir/gow1/src/ppu_recomp_00{n - 21}.cpp.obj')
            seen.append(w.share)
        self.assertEqual(seen, sorted(seen))
        self.assertGreater(seen[30], seen[10] + .05)
        self.assertLess(seen[39], .7)
        self.assertGreater(seen[-1], .95)
        self.assertEqual(w.bigs, 3)

    def test_progress_arrives_while_the_program_runs(self):
        setup.WORK.mkdir(parents=True)
        seen, real = [], setup.Progress.at
        self.addCleanup(setattr, setup.Progress, 'at', real)
        setup.Progress.at = lambda p, done, detail='': seen.append((time.monotonic(), detail))
        begin = time.monotonic()
        setup.call(sys.executable, '-c', 'import time; print("> ppu_lifter.py", flush=True); time.sleep(2)', game='gow1')
        self.assertIn('C++', seen[0][1])
        self.assertLess(seen[0][0] - begin, 1.5)
        with self.assertRaises(setup.SetupError):
            setup.call(sys.executable, '-c', 'raise SystemExit(3)', game='gow1')

    def test_recomplauncher(self):
        """Its file names our games and discs, and under it the setup prints one bar from 0 to 1."""
        its = json.loads((Path(__file__).resolve().parent.parent / 'recomplauncher.json').read_text('utf8'))
        self.assertEqual([g['id'] for g in its['games']], list(setup.GAMES))
        for g in its['games']:
            self.assertEqual(g['args'], ['--start', g['id']])
            disc = setup.GAMES[g['id']]['disc']
            ids = next(i for i in its['inputs'] if [i['id']] == g['inputs'])['check']['ids']
            self.assertEqual(ids, [disc] + [k for k, v in setup.OTHERS.items() if v == disc])
        setup.RECOMPLAUNCHER = True
        self.addCleanup(setattr, setup, 'RECOMPLAUNCHER', False)
        self.addCleanup(setattr, setup, 'span', (0.0, 1.0))
        setup.WORK.mkdir(parents=True)
        with contextlib.redirect_stdout(io.StringIO()) as out:
            setup.step('Tools', .2, .6)
            setup.Progress(100).at(50, 'half')
        self.assertEqual(out.getvalue().splitlines()[1:], ['progress 0.200 Tools', 'progress 0.400 half'])

    def test_patch(self):
        (self.dir / 'a.c').write_bytes(b'one\ntwo\nthree\nfour\nfive\n')
        patch = (b'diff --git a/a.c b/a.c\nindex 1..2 100644\n--- a/a.c\n+++ b/a.c\n@@ -1,3 +1,4 @@\n one\n-two\n+TWO\n+2\n three\n'
                 b'@@ -5 +6 @@ three\n-five\n+FIVE\n'
                 b'diff --git a/sub/new.c b/sub/new.c\nnew file mode 100644\n--- /dev/null\n+++ b/sub/new.c\n@@ -0,0 +1,2 @@\n+x\n+y\n')
        setup.apply_patch(patch, self.dir)
        self.assertEqual((self.dir / 'a.c').read_bytes(), b'one\nTWO\n2\nthree\nfour\nFIVE\n')
        self.assertEqual((self.dir / 'sub/new.c').read_bytes(), b'x\ny\n')
        for bad in (patch, b'diff --git a/../x b/../x\n@@ -0,0 +1 @@\n+x\n'):   # already applied; outside the folder
            with self.assertRaises(setup.SetupError):
                setup.apply_patch(bad, self.dir)
        self.assertFalse((self.dir.parent / 'x').exists())

    def test_messages_in_german(self):
        setup.GERMAN = True
        self.addCleanup(setattr, setup, 'GERMAN', False)
        self.refused(self.dir / 'nothing', 'Nicht gefunden')


if __name__ == '__main__':
    unittest.main()
