"""games/patch_code.py: every version can change the translated code of every other version."""
import contextlib, io, sys, tempfile, unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / 'games'))
import patch_code


class PatchCode(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.src = Path(tmp.name)
        (self.src / 'translated').write_text('hash')
        self.plain = {'ppu_recomp_000.cpp': '#include "x"\n\nvoid func_1(void)\n{ one(); }\n', 'ppu_recomp_001.cpp': '#include "x"\n\nvoid func_2(void)\n{ two(); }\n'}
        for name, text in self.plain.items():
            (self.src / name).write_text(text, newline='\n')

    def code(self):
        return {f.name: f.read_text() for f in self.src.glob('*.cpp')}

    def test_changes_may_change(self):
        patch_code.main(self.src, [('one();', 'gow_mash(); one();')])
        first = self.code()
        self.assertIn('gow_mash(); one();', first['ppu_recomp_000.cpp'])
        date = (self.src / 'ppu_recomp_000.cpp').stat().st_mtime_ns
        patch_code.main(self.src, [('one();', 'gow_mash(); one();')])
        self.assertEqual((self.code(), (self.src / 'ppu_recomp_000.cpp').stat().st_mtime_ns), (first, date))   # nothing to compile again
        patch_code.main(self.src, [('two();', 'gow_mash(); two();')])   # the next version does something else
        self.assertEqual(self.code()['ppu_recomp_000.cpp'], self.plain['ppu_recomp_000.cpp'])
        self.assertEqual(self.code()['ppu_recomp_001.cpp'].count('gow_mash(); two();'), 1)
        patch_code.main(self.src, [])
        self.assertEqual(self.code(), self.plain)

    def test_from_a_version_without_originals(self):
        changes = [('one();', 'gow_mash(); one();')]
        (self.src / 'ppu_recomp_000.cpp').write_text(self.plain['ppu_recomp_000.cpp'].replace('\nvoid', f'\n{patch_code.HEAD}\nvoid').replace(*changes[0]), newline='\n')
        patch_code.main(self.src, changes)
        self.assertEqual((self.src / 'ppu_recomp_000.orig').read_text(), self.plain['ppu_recomp_000.cpp'])

    def test_unknown_changes_are_translated_again(self):
        (self.src / 'ppu_recomp_000.cpp').write_text('void func_1(void)\n{ gow_future(); }\n')
        with self.assertRaises(SystemExit), contextlib.redirect_stdout(io.StringIO()):
            patch_code.main(self.src, [])
        self.assertFalse((self.src / 'translated').exists())   # setup.py then starts from the game's program


if __name__ == '__main__':
    unittest.main()
