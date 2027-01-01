"""Builds a "game" of a single instruction, for systems without a copy of the games such as GitHub's: everything except
the games' own code is compiled and linked the way setup.py does it.   python tests/tiny_game.py"""
import importlib.util, json, struct, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent


def program(at=0x10000):
    """A PS3 program (ELF, PowerPC 64, big endian) whose only function returns at once."""
    code = struct.pack('>I', 0x4E800020)   # blr
    names = b'\0.text\0.shstrtab\0'
    start = 64 + 56
    sections = start + len(code) + len(names)
    head = b'\x7fELF\x02\x02\x01\x66' + bytes(8) + struct.pack('>HHIQQQIHHHHHH', 2, 21, 1, at, 64, sections, 0, 64, 56, 1, 64, 3, 2)
    load = struct.pack('>IIQQQQQQ', 1, 5, start, at, at, len(code), len(code), 0x10000)
    text = struct.pack('>IIQQQQIIQQ', 1, 1, 6, at, start, len(code), 0, 0, 4, 0)
    table = struct.pack('>IIQQQQIIQQ', 7, 3, 0, 0, start + len(code), len(names), 0, 0, 1, 0)
    return head + load + code + names + bytes(64) + text + table


def main(game='gow1', at=0x10000):
    src = ROOT / 'games' / game / 'src'
    if src.exists():
        sys.exit(f'{src} exists: this is only for a folder without games.')
    src.mkdir(parents=True)
    elf, functions = src / 'tiny.elf', src / 'functions.json'
    elf.write_bytes(program(at))
    functions.write_text(json.dumps([{'start': hex(at), 'end': hex(at + 4), 'name': f'func_{at:08X}'}]))
    subprocess.run([sys.executable, '-X', 'utf8', ROOT / 'external/GoW-Ascension-Recomp/ps3kit/tools/ppu_lifter.py', elf, '--functions', functions,
                    '--chunk-lines', '150000', '-j', '1', '-o', src], check=True)
    spec = importlib.util.spec_from_file_location('build_game', ROOT / 'build-game.py')
    build = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(build)
    build.main(game, patch=False)


if __name__ == '__main__':
    main()
