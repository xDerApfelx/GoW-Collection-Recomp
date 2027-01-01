"""Translates a game again: python translate-game.py gow2
Reads work/elf/<program>.elf and writes C++/C to games/<game>/src and games/<game>/spu.
--spu translates only the SPU part again.
Needed only the first time and after changes to the tools in ps3kit/tools.
"""
import hashlib, json, os, struct, subprocess, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
KIT = ROOT / 'external/GoW-Ascension-Recomp/ps3kit/tools'
# The SPU's job manager (Sony's WWS): raw in the program, without an ELF header of its own. Size, FNV, SHA-1
MANAGERS = [(11520, 0xCEDB9A67A0C3A305, '0649835167e9e73004bb47a89ac2ba32704442fe'),   # Collection 1
            (12160, 0xFE0480B6EC4E2B40, '1620d2e08f8d3b2fad15b1052a4e162a6da22c53')]   # Volume II


def run(tool, *args, env=None):
    print('>', Path(tool).name, flush=True)
    p = subprocess.run([sys.executable, '-X', 'utf8', str(tool), *map(str, args)], cwd=ROOT,
                       env={**os.environ, 'PYTHONUTF8': '1', **(env or {})}, stdout=subprocess.PIPE,
                       stderr=subprocess.STDOUT, text=True, encoding='utf8', errors='replace')
    print('\n'.join('   ' + z[:200] for z in p.stdout.splitlines()[-4:]), flush=True)
    if p.returncode:
        sys.exit(f'{Path(tool).name} failed (code {p.returncode})')


def segments(d):
    off, n = struct.unpack('>Q', d[32:40])[0], struct.unpack('>H', d[56:58])[0]
    for i in range(n):
        t, _, o, v, _, size, _, _ = struct.unpack('>IIQQQQQQ', d[off + i * 56:off + i * 56 + 56])
        if t == 1:
            yield v, o, size


def code_end(d):
    off, n = struct.unpack('>Q', d[40:48])[0], struct.unpack('>H', d[60:62])[0]
    heads = [struct.unpack('>IIQQQQ', d[off + i * 64:off + i * 64 + 40]) for i in range(n)]
    return max(h[3] + h[5] for h in heads if h[2] & 4)


def find_manager(d):
    """(address, size, FNV) of the job manager, found by its checksum."""
    for size, fnv, sha in MANAGERS:
        for v, o, s in segments(d):
            for at in range(o + -v % 128, o + s - size, 128):
                if d[at] and hashlib.sha1(d[at:at + size]).hexdigest() == sha:
                    return at - o + v, size, fnv
    return None


def write_modules(d, out):
    """SPU modules loaded later (marked C0DEC0DE, the audio mixer for example): without a translation they run in the
    slow interpreter and the sound has gaps. Header: 4 ila | entry | size | ... | C0DEC0DE."""
    out.mkdir(parents=True, exist_ok=True)
    for f in out.glob('jobmod_*.bin'):
        f.unlink()
    n, at = 0, d.find(b'\xC0\xDE\xC0\xDE')
    while at >= 0:
        o = at - 0x20
        if o >= 0 and all(w >> 25 == 0x21 for w in struct.unpack_from('>4I', d, o)):
            entry, size = struct.unpack_from('>2I', d, o + 16)
            m = d[o:o + (size + 15 & ~15)]
            (out / f'jobmod_{hashlib.sha1(m).hexdigest()[:12]}_e{entry:04X}.bin').write_bytes(m)
            n += 1
        at = d.find(b'\xC0\xDE\xC0\xDE', at + 1)
    return n


def lift_spu(game, elf, d, work, spu):
    run(KIT / 'extract_spu_images.py', elf, '-o', work / 'spu')
    found = find_manager(d)
    if not found:
        sys.exit("The SPU's job manager was not found: the game would stay black")
    at, size, fnv = found
    if not list((work / 'spu').glob('spu_wws_pm_*')):
        run(ROOT / 'external/GoW-Ascension-Recomp/ascension/tools/extract_spu_pm.py', elf,
            work / f'spu/spu_wws_pm_at_{at:08X}.elf', '--address', hex(at), '--size', size, '--fnv', hex(fnv))
    run(KIT / 'build_spu_workloads.py', '--images', work / 'spu', '--lifted', spu, '--out', spu / 'spu_workloads.c',
        '--register-fn', f'{game}_spu_register_all', '--constructor', '--title', game, '--relift', env={'SPU_LIFT_XREGS': '1'})
    if write_modules(d, work / 'jobmods'):
        run(KIT / 'lift_jobmods.py', '--jobmods', work / 'jobmods', '--out', spu,
            '--register', spu / 'jobmods_register.c', '--symbol-prefix', game, *(['--pic'] if game in ('coo', 'gos') else []), env={'SPU_LIFT_XREGS': '1'})


def main(game, only_spu=False):
    info = json.loads((ROOT / 'launcher/games.json').read_text('utf8'))['games'][game]
    name = Path(info['elf']).stem
    elf = ROOT / 'work/elf' / info['elf']
    d = elf.read_bytes()
    work = ROOT / 'work/analysis' / info['analysis']
    src, spu = ROOT / 'games' / game / 'src', ROOT / 'games' / game / 'spu'
    for p in (work, src, spu):
        p.mkdir(parents=True, exist_ok=True)
    if only_spu:
        return lift_spu(game, elf, d, work, spu)
    run(KIT / 'ppu_loader.py', elf, '-o', str(work) + '/')
    run(KIT / 'find_functions.py', elf, '--seed-json', work / f'{name}.functions.json', '--output', work / 'functions.json')
    toc = json.loads((work / f'{name}.loader.json').read_text())['module_toc']
    for p in src.glob('ppu_recomp*'):   # with the .orig files of patch_code.py: nothing of an older translation stays
        p.unlink()
    run(KIT / 'ppu_lifter.py', elf, '--functions', work / 'functions.json', '--hle-stubs', work / f'{name}.imports.json',
        '--toc', toc, '--code-end', hex(code_end(d)), '--chunk-lines', 150000, '-j', min(12, os.cpu_count()), '-o', src)
    lift_spu(game, elf, d, work, spu)
    print('Done. Now build: .\\build-game.ps1', game)


if __name__ == '__main__':
    main(sys.argv[1], '--spu' in sys.argv)
