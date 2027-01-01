import io, struct, sys, tarfile, tempfile, unittest
from pathlib import Path

sys.path[:0] = [str(Path(__file__).parent.parent), str(Path(__file__).parent)]
import setup, tiny_game


class Systems(unittest.TestCase):
    def test_every_system_has_all_tools(self):
        self.assertEqual(set(setup.COMPILERS), set(setup.WHEELS))
        for name, wheels in setup.WHEELS.items():
            self.assertEqual([w[0] for w in wheels], ['cmake', 'ninja'], name)
        sums = [c[1] for c in setup.COMPILERS.values()] + [w[3] for ws in setup.WHEELS.values() for w in ws]
        self.assertEqual(len(sums), len(set(sums)))
        self.assertTrue(all(len(s) == 64 for s in sums))

    def test_unpacks_tar(self):
        with tempfile.TemporaryDirectory() as tmp:
            archive = Path(tmp) / 'a.tar.xz'
            with tarfile.open(archive, 'w:xz') as t:
                for name in ('top/bin/clang', 'top/arm/lib'):
                    info = tarfile.TarInfo(name)
                    info.size = 2
                    t.addfile(info, io.BytesIO(b'ok'))
            setup.unpack(archive, Path(tmp) / 'deps/linux/llvm', without=('arm',))
            self.assertEqual((Path(tmp) / 'deps/linux/llvm/bin/clang').read_bytes(), b'ok')
            self.assertFalse((Path(tmp) / 'deps/linux/llvm/arm').exists())

    def test_link_shows_the_folder(self):
        with tempfile.TemporaryDirectory() as tmp:
            real, there = Path(tmp) / 'real', Path(tmp) / 'there'
            real.mkdir()
            (real / 'file').write_text('x')
            setup.link(real, there)
            self.assertEqual((there / 'file').read_text(), 'x')
            there.rmdir() if sys.platform == 'win32' else there.unlink()
            self.assertTrue((real / 'file').exists())

    def test_tiny_program(self):
        elf = tiny_game.program()
        self.assertEqual(elf[:6], b'\x7fELF\x02\x02')
        offset, = struct.unpack_from('>Q', elf, 64 + 8)
        self.assertEqual(elf[offset:offset + 4], bytes.fromhex('4E800020'))


if __name__ == '__main__':
    unittest.main()
