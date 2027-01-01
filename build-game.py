"""Builds one game of the collection: python build-game.py gow1 [--configure]
On Linux and macOS the result is the same Windows program: Proton or Wine runs it there."""
import os, shutil, subprocess, sys, time
from pathlib import Path

ROOT = Path(__file__).resolve().parent
WINDOWS = sys.platform == 'win32'
TOOLS = ROOT / 'deps' if WINDOWS else ROOT / 'deps' / sys.platform   # as in setup.py
PYTHON = Path(sys.executable).as_posix()


def memory():
    if not WINDOWS:
        return os.sysconf('SC_PAGE_SIZE') * os.sysconf('SC_PHYS_PAGES')
    import ctypes
    status = (ctypes.c_ulonglong * 8)(64)   # MEMORYSTATUSEX: its size (and the load), then the installed memory
    ctypes.windll.kernel32.GlobalMemoryStatusEx(status)
    return status[1]


def run(*command):
    if code := subprocess.run([str(c) for c in command]).returncode:
        sys.exit(code)


def configure(game, build, *more):
    r = ROOT.as_posix()
    run('cmake', '-S', f'{r}/games', '-B', build, '-G', 'Ninja', f'-DGAME={game}', f'-DCMAKE_TOOLCHAIN_FILE={r}/cmake/llvm-mingw.cmake',
        '-DCMAKE_BUILD_TYPE=Release', '-DCMAKE_C_FLAGS_RELEASE=-O2 -DNDEBUG', '-DCMAKE_CXX_FLAGS_RELEASE=-O2 -DNDEBUG',
        '-DPS3RECOMP_FFMPEG_RUNTIME=ON', f'-DPS3RECOMP_FFMPEG_INCLUDE_DIR={r}/deps/ffmpeg/include', '-DPS3RECOMP_PAD_SDL2=ON',
        f'-DSDL2_DIR={r}/deps/SDL2-2.32.10/cmake', f'-DPython3_EXECUTABLE={PYTHON}', *more)


def main(game, again=False, patch=True):
    os.environ['PATH'] = os.pathsep.join([str(TOOLS / 'llvm-mingw/bin'), str(TOOLS / 'cmake/bin'), str(TOOLS / 'ninja'), os.environ['PATH']])
    build = ROOT / 'build' / game
    cache = build / 'CMakeCache.txt'
    if cache.exists():   # from another place, another Python or another system: start over
        known = cache.read_text('utf8', 'replace').splitlines()
        if f'CMAKE_HOME_DIRECTORY:INTERNAL={ROOT.as_posix()}/games' not in known or not any('Python3_EXECUTABLE' in z and z.endswith('=' + PYTHON) for z in known):
            cache.unlink()
            (build / 'build.ninja').unlink(missing_ok=True)
    if again or not (build / 'build.ninja').exists():
        configure(game, build)
    if patch:
        run(PYTHON, ROOT / 'games/patch_code.py', game)
    jobs = max(1, min(7, os.cpu_count() or 1, memory() // (4 << 30)))   # the large translated files need 2-4 GB of RAM each
    print('jobs', jobs, flush=True)   # setup.py reads this
    run('ninja', '-C', build, '-j', jobs, '-k', 0, game)
    for f in ('ffmpeg/bin/avcodec-63.dll', 'ffmpeg/bin/avutil-61.dll', 'ffmpeg/bin/swresample-7.dll', 'SDL2-2.32.10/lib/x64/SDL2.dll'):
        source, target = ROOT / 'deps' / f, build / Path(f).name
        if not target.exists() or (a := source.stat()).st_size != (b := target.stat()).st_size or int(a.st_mtime) != int(b.st_mtime):
            shutil.copy2(source, target)   # the same file may be in use
    (build / 'built').write_text(time.strftime('%Y-%m-%dT%H:%M:%S\n'))   # the launcher offers to build again when its sources are newer


if __name__ == '__main__':
    main(sys.argv[1], '--configure' in sys.argv)
