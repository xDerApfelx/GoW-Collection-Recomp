"""Builds and runs mash_test.c if the compiler has been set up."""
import subprocess, tempfile, unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CLANG = ROOT / 'deps/llvm-mingw/bin/clang.exe'


class Mash(unittest.TestCase):
    @unittest.skipUnless(CLANG.exists(), 'compiler not downloaded')
    def test_holding_counts_as_mashing(self):
        with tempfile.TemporaryDirectory() as tmp:
            exe = Path(tmp) / 'mash_test.exe'
            subprocess.run([CLANG, '-Wall', '-Wextra', '-Werror', ROOT / 'tests/mash_test.c', '-o', exe], check=True)
            self.assertIn('ok', subprocess.run([exe], check=True, capture_output=True, text=True).stdout)
