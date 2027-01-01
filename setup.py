"""Sets everything up from your own copy of the games. The launcher runs this; by hand it needs Python 3.12.

    python setup.py "D:\\Games\\God of War Collection" "D:\\Games\\Volume II.iso"

A copy can be an extracted disc folder, a jailbreak folder (both hold PS3_GAME) or a decrypted ISO. Folders are
only read, never changed. An ISO is unpacked to work/disc, which needs as much free space as the ISO itself.
On Linux and macOS the games become the same Windows programs, for Proton or Wine: python3 setup.py "/games/God of War"
Running it again continues where it stopped. Everything it does is written to work/setup.log."""
import argparse, hashlib, json, math, os, queue, re, shutil, struct, platform, subprocess, sys, tarfile, threading, time, urllib.request, zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent
DEPS, WORK, CACHE = ROOT / 'deps', ROOT / 'work', ROOT / 'deps/_download'
GAMES = json.loads((ROOT / 'launcher/games.json').read_text('utf8'))['games']
OTHERS = {   # the other discs of the two collections -> the one our changes are made for
    'BCES00800': 'BCES00791', 'BCUS98229': 'BCES00791', 'BLJM60200': 'BCES00791',
    'BCES01278': 'BCES01277', 'BCUS98289': 'BCES01277', 'BCAS20175': 'BCES01277', 'BCJS30080': 'BCES01277'}
KIT_COMMIT = '02cd4d8984978ba9ce7f73c58a8a5198ae92c766'
KIT = ROOT / 'external/GoW-Ascension-Recomp'
GITHUB = 'https://github.com/'
PYPI = 'https://files.pythonhosted.org/packages/'
KEY_VAULT = 'https://raw.githubusercontent.com/RPCS3/rpcs3/v0.0.44/rpcs3/Crypto/key_vault.cpp'
FSR = GITHUB + 'GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/raw/v2.4.0/Kits/FidelityFX/signedbin/'
SECTOR = 2048
SYSTEM = sys.platform   # win32, linux or darwin
TOOLS = DEPS if SYSTEM == 'win32' else DEPS / SYSTEM   # programs for this system; what the games load is for Windows everywhere


GERMAN = '--german' in sys.argv
RECOMPLAUNCHER = os.environ.get('RECOMPLAUNCHER') == '1'   # it runs this by itself, see recomplauncher.json, and wants one bar for everything
span = 0.0, 1.0   # the part of that bar the current step has


class SetupError(Exception):
    pass


def T(english, german):
    return german if GERMAN else english


def log(text):
    WORK.mkdir(parents=True, exist_ok=True)
    with open(WORK / 'setup.log', 'a', encoding='utf8') as f:
        f.write(text + '\n')


def say(text):
    print(text, flush=True)
    log(text)


def step(text, start, end):
    global span
    span = start, end
    say(text)
    if RECOMPLAUNCHER:
        print(f'progress {start:.3f} {text}', flush=True)


class Progress:
    """Prints the percentage and what is being done: a line each for the launcher, one line that changes in a terminal."""
    def __init__(self, total):
        self.total, self.shown = max(1, total), None

    def at(self, done, detail=''):
        percent = min(100, int(done * 100 / self.total))
        if (percent, detail) != self.shown:
            self.shown = percent, detail
            line = f'   {percent} %  {detail}'.rstrip()
            if RECOMPLAUNCHER:
                line = f'progress {span[0] + (span[1] - span[0]) * percent / 100:.3f} {detail}'.rstrip()
            print(line.ljust(100), end='\r', flush=True) if sys.stdout.isatty() and percent < 100 else print(line, flush=True)


def sha256(path):
    with open(path, 'rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


# ---- Tools -----------------------------------------------------------------------------------------------------------
def download(url, want=None, name=None):
    """Downloads into deps/_download, once. want: the SHA-256 the file must have."""
    CACHE.mkdir(parents=True, exist_ok=True)
    target = CACHE / (name or url.rsplit('/', 1)[1])
    if not target.exists():
        say(T(f'   Downloading {target.name}', f'   Lade {target.name}'))
        part = target.with_name(target.name + '.part')
        with urllib.request.urlopen(urllib.request.Request(url, headers={'User-Agent': 'setup'}), timeout=60) as r, open(part, 'wb') as f:
            p, done = Progress(int(r.headers.get('Content-Length') or 0)), 0
            while b := r.read(1 << 18):
                f.write(b)
                done += len(b)
                if p.total > 1:
                    p.at(done, T(f'{done >> 20} of {p.total >> 20} MB', f'{done >> 20} von {p.total >> 20} MB'))
        part.replace(target)
    if want and sha256(target) != want:
        target.unlink()
        raise SetupError(T(f'{target.name} is damaged or was changed. Please run the setup again.', f'{target.name} ist beschädigt oder wurde verändert. Bitte die Einrichtung noch einmal starten.'))
    return target


def unpack(archive, target, part='', without=()):
    """Unpacks a ZIP or tar.xz whose files are all in one top folder, without that folder. part: only this folder of it."""
    say(T(f'   Unpacking {archive.name}', f'   Entpacke {archive.name}'))
    tmp = target.with_name(target.name + '.new')
    shutil.rmtree(tmp, ignore_errors=True)
    def wanted(name):
        return name.startswith(part) and not any(f'/{w}/' in name for w in without)
    if archive.name.endswith('.tar.xz'):
        with tarfile.open(archive) as t:
            t.extractall(tmp, [m for m in t if wanted(m.name)], filter='data')
    else:
        with zipfile.ZipFile(archive) as z:
            z.extractall(tmp, [n for n in z.namelist() if wanted(n)])
    target.parent.mkdir(parents=True, exist_ok=True)
    (tmp / part if part else next(tmp.iterdir())).rename(target)
    shutil.rmtree(tmp)


def tools():
    if SYSTEM not in COMPILERS or SYSTEM == 'linux' and platform.machine() != 'x86_64':
        raise SetupError(T(f'There are no tools for this system ({SYSTEM}, {platform.machine()}).', f'Für dieses System gibt es keine Werkzeuge ({SYSTEM}, {platform.machine()}).'))
    if not (TOOLS / 'llvm-mingw').exists():
        name, want = COMPILERS[SYSTEM]
        unpack(download(GITHUB + 'mstorsjo/llvm-mingw/releases/download/20261215/llvm-mingw-20261215-ucrt-' + name, want), TOOLS / 'llvm-mingw',
               without=('armv7-w64-mingw32', 'i686-w64-mingw32', 'aarch64-w64-mingw32'))   # other processors, 0.2 GB
    if not (DEPS / 'SDL2-2.32.10').exists():
        unpack(download(GITHUB + 'libsdl-org/SDL/releases/download/release-2.32.10/SDL2-devel-2.32.10-VC.zip',
                        'af347939395a58b365846aaea27391e69f9ec9d4dd650d6ac40802159b418a6e'), DEPS / 'SDL2-2.32.10')
    if not (DEPS / 'ffmpeg').exists():   # a month's last build: BtbN keeps those, the daily ones go after two weeks
        unpack(download(GITHUB + 'BtbN/FFmpeg-Builds/releases/download/autobuild-2026-12-31-12-43/ffmpeg-n9.1-70-g8012bd6348-win64-lgpl-shared-9.1.zip',
                        'c673ee8c24b61fcbbd7dba23e7f18a30dd4087f995c728b647ad2e4f2faab6bb'), DEPS / 'ffmpeg')
    fsr = DEPS / 'fidelityfx-2.4.0'
    for name, want in FSR_FILES.items():
        if not (fsr / name).exists():
            fsr.mkdir(parents=True, exist_ok=True)
            shutil.copy(download(FSR + name, want), fsr / name)
    for name, part, url, want in WHEELS[SYSTEM]:
        if not (TOOLS / name).exists():
            unpack(download(PYPI + url, want), TOOLS / name, part)
    if SYSTEM != 'win32':   # a ZIP does not say which files are programs
        for f in (TOOLS / 'ninja/ninja', *(TOOLS / 'cmake/bin').iterdir()):
            f.chmod(0o755)
    shutil.rmtree(CACHE, ignore_errors=True)   # 0.3 GB, all of it unpacked now


COMPILERS = {   # one version for all: the games are the same everywhere
    'win32': ('x86_64.zip', '3a8a99a53ba23f48e8f9c41214e3170a97aeb1b0b7d9dd2eb4e2c514669a2797'),
    'linux': ('ubuntu-22.04-x86_64.tar.xz', '7f4e94c4c3a22644d55d161c15c3c0cb4aae2373a83af87e460bb8c0af7058be'),
    'darwin': ('macos-universal.tar.xz', 'b4351e7d29b9b0a706802a29e9006b0c617e06608d8d781d521d463c783bf46c'),
}
WHEELS = {'win32': (
    ('cmake', 'cmake/data', '2c/ce/475f5b71b30c31072d2ad0740fac7a34c9971e94aea4ee9bf64813dba7ad/cmake-4.5.2-py3-none-win_amd64.whl',
     'e09c9d6a270c6c2dbf3cc281003c2e9b99d6675a17256b6ea8bbf27be88c88e4'),
    ('ninja', 'ninja-1.13.2.data/scripts', '3f/dd/3766b5f4d32e8a9b97d195496b0b01fbbe2e1a41669dab0cd6492a6ce199/ninja-1.13.2-py3-none-win_amd64.whl',
     '1293f4078278b70d0ee4b6cc8f3a9e030656c9b2f59909970343c4fe76070118'),
), 'linux': (
    ('cmake', 'cmake/data', 'fe/82/22f487c08968f1d3251f1afbe2dc2261f1bf3f92d99297f664868526a16c/cmake-4.5.2-py3-none-manylinux2014_x86_64.manylinux_2_17_x86_64.whl',
     '5e0d6b0a0e2a1feef1d9e6d5b902cc50778adffd5f1b0117981a50da08cb01cb'),
    ('ninja', 'ninja-1.13.2.data/scripts', '6e/53/ebfed7b689c338dd8ebeec9c0730c8d56821292f14e2536e5f3ef1a05744/ninja-1.13.2-py3-none-manylinux2014_x86_64.manylinux_2_17_x86_64.whl',
     '65a24341b5ac09fcadcc37082660be40a94174e51a937fabf6e2cae26225fa2c'),
), 'darwin': (
    ('cmake', 'cmake/data', '7e/39/d0cde8b4b9ff1966d42aa3da75e23274462f4735f631e8398bd561387287/cmake-4.5.2-py3-none-macosx_10_10_universal2.whl',
     '3babd61f17ad99759fc0f1a3a2ad44bf1afd710bee360874d5c9533ee2af22f8'),
    ('ninja', 'ninja-1.13.2.data/scripts', 'b5/b8/90a9518f2264637084d6199bc20c2f3fb97fefc4c474d277720150c3bd6d/ninja-1.13.2-py3-none-macosx_10_9_universal2.whl',
     'fd82e26c0706ad4ab88e5fdd26f3fab0a987a90f810160f6c322e752c6af298b'),
)}
FSR_FILES = {
    'amd_fidelityfx_loader_dx12.dll': 'e2191d3c0828be45eb8affd4e3ec0378f2293adc345b772a7170edcf3b021ecb',
    'amd_fidelityfx_upscaler_dx12.dll': 'aad4fccccb29084a655f9a4f9f613bd22c8c03fb4a0f8840148cc6543b4ccace',
}


def runtime():
    """The PS3 runtime at the commit our patch was made for."""
    patch = ROOT / 'patches/ps3kit.patch'
    stamp = KIT / 'patched'
    if KIT.exists():
        if not stamp.exists() or stamp.read_text() == sha256(patch):   # without a stamp it is a checkout of your own: left alone
            return
        shutil.rmtree(KIT)
    unpack(download(f'https://codeload.github.com/bc160201983/GoW-Ascension-Recomp/zip/{KIT_COMMIT}', name=f'ps3kit-{KIT_COMMIT[:7]}.zip'), KIT)
    try:
        apply_patch(patch.read_bytes(), KIT)
        stamp.write_text(sha256(patch))
    except SetupError:
        shutil.rmtree(KIT)
        raise


def apply_patch(patch, root):
    """Applies a Git patch. Strict: every line has to be exactly where the patch expects it."""
    wrong = SetupError(T('The patch does not fit the PS3 runtime.', 'Der Patch passt nicht zur PS3-Laufzeit.'))
    for part in re.split(rb'(?m)^diff --git ', patch)[1:]:
        lines = part.split(b'\n')
        name = re.fullmatch(rb'a/(.+) b/\1', lines[0])
        if not name or '..' in (name := name[1].decode()).split('/'):
            raise wrong
        target = root / name
        old = target.read_bytes().split(b'\n') if target.exists() else []
        new, at, i = [], 0, 0
        while i < len(lines):
            hunk = re.match(rb'@@ -(\d+)(?:,(\d+))? \+\d+(?:,(\d+))? @@', lines[i])
            i += 1
            if not hunk:
                continue
            start, take, give = (int(x) if x is not None else 1 for x in hunk.groups())
            start = start - 1 if take else start
            new += old[at:start]
            at = start
            while take or give:
                kind, text = lines[i][:1], lines[i][1:]
                if kind in (b' ', b'-'):
                    if at >= len(old) or old[at] != text:
                        raise wrong
                    at, take = at + 1, take - 1
                if kind in (b' ', b'+'):
                    new.append(text)
                    give -= 1
                if kind not in (b' ', b'-', b'+'):
                    raise wrong
                i += 1
        if not old:
            new.append(b'')   # the newline at the end of a new file
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(b'\n'.join(new + old[at:]))


def translate(game):
    """The game's program as C++ in games/<game>/src and spu, again when the translator itself has changed."""
    made = ROOT / 'games' / game / 'src/translated'
    h = hashlib.sha256()
    for f in (ROOT / 'translate-game.py', *sorted((KIT / 'ps3kit/tools').rglob('*.py'))):
        h.update(f.read_bytes())
    if not made.exists() or made.read_text() != h.hexdigest():   # so a change to translate-game.py costs every player a new translation
        for f in made.parent.glob('ppu_recomp*'):   # with the .orig files of patch_code.py: nothing of an older one stays
            f.unlink()
        call(sys.executable, '-X', 'utf8', ROOT / 'translate-game.py', game, game=game, end=15)
        made.write_text(h.hexdigest())


STEPS = {   # tool -> how far the translation is when it starts, and what it does
    'ppu_loader.py': (0, 'Reading the program', 'Lese das Programm'),
    'find_functions.py': (.02, 'Finding its functions', 'Suche seine Funktionen'),
    'ppu_lifter.py': (.2, 'Translating the program to C++', 'Übersetze das Programm in C++'),
    'extract_spu_images.py': (.65, 'Finding the code for the second processor (SPU)', 'Suche den Code für den zweiten Prozessor (SPU)'),
    'build_spu_workloads.py': (.7, 'Translating the code for the SPU', 'Übersetze den Code für die SPU'),
    'lift_jobmods.py': (.88, 'Translating the sound mixer', 'Übersetze den Tonmischer'),
}


class Work:
    """How far one game is, from the output of the translator and of ninja. Nearly all files are done in seconds, and the
    few with the translated program take most of the time: they count by the time they usually need, so the bar keeps moving."""
    def __init__(self, big, clock=time.monotonic):
        self.big, self.clock, self.jobs, self.each = max(1, big), clock, 1, 40.0
        self.share, self.detail, self.files, self.bigs, self.started = 0.0, '', (0, 1), 0, None

    def line(self, line):
        if m := re.match(r'> (\S+)', line):
            if m[1] in STEPS:
                self.share, self.detail = STEPS[m[1]][0], T(*STEPS[m[1]][1:])
        elif m := re.match(r'jobs (\d+)', line):
            self.jobs = int(m[1])
            self.started = [self.clock()] * min(self.jobs, self.big)
        elif (m := re.match(r'\[(\d+)/(\d+)\] ((?:Building|Linking) .*)', line)) and self.started is not None:
            self.files = int(m[1]), int(m[2])
            name = re.split(r'[\\/ ]', m[3])[-1].removesuffix('.obj')
            self.detail = T(f'Compiled {name} ({m[1]} of {m[2]})', f'{name} kompiliert ({m[1]} von {m[2]})')
            if name.startswith('ppu_recomp_') and self.started:
                self.bigs += 1
                self.each = max(5.0, self.clock() - self.started.pop(0))
                if self.bigs + len(self.started) < self.big:
                    self.started.append(self.clock())
        self.tick()

    def tick(self):
        if self.started is not None:
            part = self.bigs + sum(.9 * (1 - math.exp(-1.5 * (self.clock() - s) / self.each)) for s in self.started)
            self.share = max(self.share, .1 * self.files[0] / self.files[1] + .88 * min(1, part / self.big))
            if self.started and self.files[0] - self.bigs >= self.files[1] - self.big - 1:   # only these and the linking are left
                self.detail = T(f'Compiling the largest files: {self.bigs} of {self.big} done', f'Kompiliere die größten Dateien: {self.bigs} von {self.big} fertig')


def call(*command, game, start=0, end=100):
    """Runs a program. Its output goes to the log; shown is how far the game is, from start to end percent."""
    log('> ' + ' '.join(str(c) for c in command))
    env = {**os.environ, 'PYTHONUTF8': '1'}
    p = subprocess.Popen([str(c) for c in command], cwd=ROOT, env=env, stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
    lines = queue.Queue()

    def read():
        for x in p.stdout:
            lines.put(x)
        lines.put(None)
    threading.Thread(target=read, daemon=True).start()
    progress, work = Progress(100), Work(len(list((ROOT / 'games' / game / 'src').glob('ppu_recomp_*.cpp'))))
    with open(WORK / 'setup.log', 'ab') as f:
        while True:
            try:
                line = lines.get(timeout=1)
            except queue.Empty:
                line = b''
            if line is None:
                break
            f.write(line)
            work.line(line.decode('utf8', 'replace').strip())
            progress.at(start + (end - start) * min(.99, work.share), work.detail)
    if p.wait():
        raise SetupError(T(f'A step failed (code {p.returncode}). The details are in {WORK / "setup.log"}.', f'Ein Schritt ist gescheitert (Code {p.returncode}). Einzelheiten stehen in {WORK / "setup.log"}.'))


# ---- Your copy of the games ------------------------------------------------------------------------------------------
class Iso:
    """Reads the files of a decrypted PS3 ISO (ISO 9660 with or without Joliet names, files over 4 GB included)."""
    def __init__(self, path):
        self.f = open(path, 'rb')
        root = None
        for sector in range(16, 32):
            d = self.read(sector * SECTOR, SECTOR)
            if d[1:6] != b'CD001' or d[0] == 255:
                break
            if d[0] == 1 or d[0] == 2 and d[88:91] in (b'%/@', b'%/C', b'%/E'):
                root, self.names = d[156:190], 'utf-16-be' if d[0] == 2 else 'latin-1'
        if not root:
            raise SetupError(T('This file is not an ISO image of a disc.', 'Diese Datei ist keine ISO einer Disc.'))
        self.files = {}   # lower-case path -> (path, [(offset, size), ...])
        self.walk(root, '', 0)

    def read(self, at, n):
        self.f.seek(at)
        return self.f.read(n)

    def walk(self, record, path, depth):
        if depth > 16:
            raise SetupError(T('The ISO image is damaged.', 'Die ISO ist beschädigt.'))
        start, size = struct.unpack_from('<I', record, 2)[0], struct.unpack_from('<I', record, 10)[0]
        d, at, parts = self.read(start * SECTOR, size), 0, []
        while at < len(d):
            n = d[at]
            if n == 0:   # the rest of the sector is empty
                at = (at // SECTOR + 1) * SECTOR
                continue
            r = d[at:at + n]
            at += n
            raw = r[33:33 + r[32]]
            if raw in (b'\0', b'\1'):
                continue
            name = raw.decode(self.names).split(';')[0].rstrip('.')
            if name in ('', '..') or any(c in name for c in '\\/:'):
                raise SetupError(T('The ISO image is damaged.', 'Die ISO ist beschädigt.'))
            full = f'{path}{name}'
            if r[25] & 2:
                self.walk(r, full + '/', depth + 1)
                continue
            parts.append((struct.unpack_from('<I', r, 2)[0] * SECTOR, struct.unpack_from('<I', r, 10)[0]))
            if not r[25] & 0x80:   # files over 4 GB come in several parts
                self.files[full.lower()] = (full, parts)
                parts = []

    def open(self, name):
        _, parts = self.files[name.lower()]
        return b''.join(self.read(o, n) for o, n in parts)

    def has(self, name):
        return name.lower() in self.files

    def unpack(self, target):
        """Everything in PS3_GAME, the part the games need."""
        todo = [v for k, v in self.files.items() if k.startswith('ps3_game/')]
        total, done = sum(n for _, p in todo for _, n in p), 0
        free = shutil.disk_usage(target).free
        if free < total + (2 << 30):
            raise SetupError(T(f'Not enough space: the ISO needs {total / 1e9:.0f} GB and 2 GB more, {free / 1e9:.0f} GB are free.', f'Zu wenig Platz: Die ISO braucht {total / 1e9:.0f} GB und 2 GB dazu, frei sind {free / 1e9:.0f} GB.'))
        progress = Progress(total)
        for name, parts in todo:
            p = target / name
            p.parent.mkdir(parents=True, exist_ok=True)
            with open(p, 'wb') as out:
                for o, n in parts:
                    self.f.seek(o)
                    while n:
                        b = self.f.read(min(n, 16 << 20))
                        if not b:
                            raise SetupError(T('The ISO image ends too early. It was not copied completely.', 'Die ISO hört zu früh auf. Sie wurde nicht vollständig kopiert.'))
                        out.write(b)
                        n -= len(b)
                        done += len(b)
                        progress.at(done, name)


class Folder:
    def __init__(self, path):
        around = path, path.parent, path.parent.parent   # the folder itself or one inside it
        for places in around, path.iterdir():
            found = [p for p in places if (p / 'PS3_GAME/PARAM.SFO').exists()]
            if len(found) > 1 and places is not around:
                raise SetupError(T(f'There are {len(found)} games in {path}. Choose the folder of one game.', f'In {path} liegen {len(found)} Spiele. Wähle den Ordner eines Spiels.'))
            if found:
                self.path = found[0]
                return
        raise SetupError(T(f'There is no PS3_GAME folder in {path}.', f'In {path} gibt es keinen Ordner PS3_GAME.'))

    def open(self, name):
        return (self.path / name).read_bytes()

    def has(self, name):
        return (self.path / name).exists()


def about(sfo):
    """The texts in a PARAM.SFO, such as TITLE_ID, TITLE and VERSION."""
    if sfo[:4] != b'\0PSF':
        raise SetupError(T('This copy is still encrypted. An ISO has to be decrypted first (.dec.iso), see README.', 'Diese Kopie ist noch verschlüsselt. Eine ISO muss erst entschlüsselt werden (.dec.iso), siehe README.'))
    keys, data, n = struct.unpack_from('<3I', sfo, 8)
    found = {}
    for i in range(n):
        k, kind, size, _, o = struct.unpack_from('<HHIII', sfo, 20 + i * 16)
        if kind != 0x404:   # a number
            found[sfo[keys + k:].split(b'\0', 1)[0].decode('ascii', 'replace')] = ' '.join(sfo[data + o:data + o + size].split(b'\0', 1)[0].decode('utf8', 'replace').split())
    return found


def identify(path):
    """Opens one copy and checks that it can be used. Returns (source, disc ID)."""
    path = Path(path)
    if not path.exists():
        raise SetupError(T(f'Not found: {path}', f'Nicht gefunden: {path}'))
    try:
        source = Folder(path) if path.is_dir() else Iso(path)
        if not source.has('PS3_GAME/PARAM.SFO'):
            raise SetupError(T(f'There is no PS3 game in {path.name}. The originals for PS2 and PSP do not work, only the two PS3 collections do.',
                               f'In {path.name} ist kein PS3-Spiel. Die Originale für PS2 und PSP gehen nicht, nur die beiden PS3-Sammlungen.'))
        info = about(source.open('PS3_GAME/PARAM.SFO'))
    except (struct.error, IndexError, UnicodeDecodeError):
        raise SetupError(T('This copy is damaged.', 'Diese Kopie ist beschädigt.')) from None
    disc, title = info.get('TITLE_ID', '?'), info.get('TITLE', '?')
    games = [g for g in GAMES.values() if g['disc'] == disc]
    if not games:
        what = f'{title} ({disc}, version {info.get("VERSION", "?")})'
        if ours := OTHERS.get(disc):
            say(T(f'{what} has never been tested. Only the European discs BCES00791 and BCES01277 are. Try it: the setup checks whether its programs are the same. Please report on the Support page whether it works.',
                  f'{what} wurde noch nie getestet, nur die europäischen Discs BCES00791 und BCES01277. Probier es aus: Die Einrichtung prüft, ob die Programme gleich sind. Bitte melde auf der Hilfe-Seite, ob es geht.'))
            disc, games = ours, [g for g in GAMES.values() if g['disc'] == ours]
    if not games:
        raise SetupError(T(f'This is {what}. The launcher needs God of War Collection (BCES00791) or God of War Collection: Volume II (BCES01277).',
                           f'Das ist {what}. Der Launcher braucht God of War Collection (BCES00791) oder God of War Collection: Volume II (BCES01277).'))
    for g in games:
        name = 'PS3_GAME/USRDIR/' + g['self']
        if not source.has(name):
            raise SetupError(T(f'{g["self"]} is missing in {path.name}.', f'{g["self"]} fehlt in {path.name}.'))
        program = source.open(name)
        if program[:4] not in (b'SCE\0', b'\x7fELF'):
            raise SetupError(T(f'{path.name} is still encrypted. Decrypt the ISO first (.dec.iso), see README.', f'{path.name} ist noch verschlüsselt. Die ISO erst entschlüsseln (.dec.iso), siehe README.'))
        kind = int.from_bytes(program[0x28:0x30], 'big') + 12
        if program[:4] == b'SCE\0' and program[kind:kind + 4] == b'\0\0\0\x08':   # from the PlayStation Store, as updates are
            raise SetupError(T(f'In {path.name}, the PS3 update is mixed into the disc: {g["self"]} was replaced. Choose a copy without the update (version 01.00). An update installed in RPCS3 or on a PS3 does not matter, as it lies in a folder of its own.',
                               f'In {path.name} ist das PS3-Update in die Disc gemischt: {g["self"]} wurde ersetzt. Wähle eine Kopie ohne Update (Version 01.00). Ein in RPCS3 oder auf der PS3 installiertes Update stört nicht, denn es liegt in einem eigenen Ordner.'))
    return source, disc


def link(folder, there):
    """Makes the folder appear in a second place, without a copy. On Windows a junction, which needs no special rights."""
    if SYSTEM == 'win32':
        import _winapi
        try:
            return _winapi.CreateJunction(str(folder), str(there))
        except OSError:   # Wine may not have junctions
            if there.exists():
                there.rmdir()
    os.symlink(folder, there, target_is_directory=True)


def take(path):
    """Checks one copy and makes it available as work/disc/<disc>/PS3_GAME. Returns the disc's ID."""
    source, disc = identify(path)
    path = Path(path)
    target = WORK / 'disc' / disc
    there = target / 'PS3_GAME'
    target.mkdir(parents=True, exist_ok=True)
    if isinstance(source, Folder):
        if os.path.isjunction(there):
            os.rmdir(there)   # only the link, never what it points to
        elif there.is_symlink():
            there.unlink()
        elif there.exists() and not (target / 'complete').exists():
            shutil.rmtree(there)   # what is left of an ISO that was not unpacked completely
        if not there.exists():
            link(source.path.resolve() / 'PS3_GAME', there)
    elif not (target / 'complete').exists():
        if os.path.isjunction(there) or there.is_symlink():
            raise SetupError(T(f'{disc} is already set up from a folder.', f'{disc} ist schon aus einem Ordner eingerichtet.'))
        say(T(f'   Unpacking {path.name}', f'   Entpacke {path.name}'))
        source.unpack(target)
        (target / 'complete').touch()
    say(f'   {disc}: ' + ', '.join(g['name'] for g in GAMES.values() if g['disc'] == disc))
    return disc


def app_keys(revision):
    """The PS3's public program key of one revision, from the source code of RPCS3: none is kept in this project."""
    with urllib.request.urlopen(urllib.request.Request(KEY_VAULT, headers={'User-Agent': 'setup'}), timeout=60) as r:
        source = r.read().decode('utf8')
    return re.findall(r'sk_APP_arr\.emplace_back\(\w+, \w+, 0x0*%X, KEY_APP,\s*"(\w{64})",\s*"(\w{32})"' % revision, source)


def decrypt(game):
    """work/elf/<program>.elf, checked against the known checksum."""
    g = GAMES[game]
    target = WORK / 'elf' / g['elf']
    if target.exists() and sha256(target) == g['sha256']:
        return
    target.parent.mkdir(parents=True, exist_ok=True)
    source = WORK / 'disc' / g['disc'] / 'PS3_GAME/USRDIR' / g['self']
    for f in (source, source.with_suffix('.elf')):   # decrypted by hand, in place of the original or next to it
        if f.exists() and sha256(f) == g['sha256']:
            shutil.copy(f, target)
            return
    changed = SetupError(T(f'{g["self"]} is a changed program or a different version of the game. Only the original European discs (01.00) work.',
                           f'{g["self"]} ist ein verändertes Programm oder eine andere Version des Spiels. Nur die europäischen Original-Discs (01.00) gehen.'))
    info = about((WORK / 'disc' / g['disc'] / 'PS3_GAME/PARAM.SFO').read_bytes())
    if info.get('TITLE_ID') != g['disc']:
        name = f'{info.get("TITLE")} ({info.get("TITLE_ID")}, version {info.get("VERSION")}, {g["self"]} {sha256(source)[:16]})'
        changed = SetupError(T(f'This edition contains a different program than the European disc, so it cannot be built yet. Please report it on the Support page with this line: {name}',
                               f'Diese Ausgabe enthält ein anderes Programm als die europäische Disc und lässt sich deshalb noch nicht bauen. Bitte melde sie auf der Hilfe-Seite mit dieser Zeile: {name}'))
    with open(source, 'rb') as f:
        head = f.read(10)
    if head[:4] != b'SCE\0':
        raise changed
    keys = WORK / 'decrypt.txt'
    out = target.with_suffix('.new')
    try:
        keys.write_text(''.join(f'[appldr]\ntype=SELF\nrevision={head[9]:04X}\nself_type=APP\nerk={e}\nriv={r}\n' for e, r in app_keys(head[9])))
        # unself.py is GPL code of the runtime's project: run as a program of its own, not a part of this one
        p = subprocess.run([sys.executable, '-c', 'import sys; sys.path.insert(0, sys.argv[1]); import unself; '
                            'open(sys.argv[3], "wb").write(unself.decrypt_self(open(sys.argv[2], "rb").read()))',
                            str(KIT / 'ascension/launcher/app'), str(source), str(out)],
                           env={**os.environ, 'PS3_KEYS': str(keys)}, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE, text=True)
        if p.returncode:
            log(p.stderr)
        if p.returncode or sha256(out) != g['sha256']:
            raise changed
        out.replace(target)
    finally:
        keys.unlink(missing_ok=True)
        out.unlink(missing_ok=True)


# ---- Everything in order ---------------------------------------------------------------------------------------------
def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument('copy', nargs='*', help='folder or decrypted ISO of God of War Collection and/or Volume II')
    p.add_argument('--games', help='only these, for example gow1,gos', type=lambda s: s.split(','))
    p.add_argument('--check', action='store_true', help='only check and decrypt, do not build')
    p.add_argument('--german', action='store_true', help='messages in German')
    p.add_argument('--identify', action='store_true', help='only print which disc a copy is')
    a = p.parse_args()
    if a.identify:
        for c in a.copy:
            print(identify(c)[1])
        return
    if unknown := set(a.games or []) - set(GAMES):
        raise SetupError(f'Unknown game: {", ".join(unknown)}')
    WORK.mkdir(exist_ok=True)
    (WORK / 'setup.log').write_text('', 'utf8')
    log(f'Python {sys.version}, {platform.platform()}, {len(str(ROOT))} characters in the path')
    if SYSTEM == 'win32' and len(str(ROOT)) > 90:   # the compiler's files lie deep below it, and Windows allows 260
        raise SetupError(T(f'The path {ROOT} is too long. Move the folder to a shorter one, such as C:\\Games\\GoW.', f'Der Pfad {ROOT} ist zu lang. Bitte den Ordner an einen kürzeren Ort legen, zum Beispiel C:\\Games\\GoW.'))
    step(T('[1/4] Your games', '[1/4] Deine Spiele'), 0, .1)
    for c in a.copy:
        take(c)
    games = [g for g in (a.games or GAMES) if (WORK / 'disc' / GAMES[g]['disc'] / 'PS3_GAME').exists()]
    if not games:
        raise SetupError(T('No game found. Choose the folder or ISO of your copy.', 'Kein Spiel gefunden. Wähle den Ordner oder die ISO deiner Kopie.'))
    step(T('[2/4] Tools', '[2/4] Werkzeuge'), .1, .2)
    runtime()
    if not a.check:
        tools()
    step(T('[3/4] Program files', '[3/4] Programmdateien'), .2, .2)
    for g in games:
        decrypt(g)
        say(f'   {GAMES[g]["name"]}: ok')
    if a.check:
        return
    for n, g in enumerate(games, 1):
        step(T('[4/4] Building ', '[4/4] Baue ') + f'{GAMES[g]["name"]} ({n}/{len(games)})', .2 + .8 * (n - 1) / len(games), .2 + .8 * n / len(games))
        translate(g)
        call(sys.executable, '-X', 'utf8', ROOT / 'build-game.py', g, game=g, start=15)
    step(T('Done.', 'Fertig.'), 1, 1)


if __name__ == '__main__':
    code = 0
    sys.stdout.reconfigure(encoding='utf8')
    try:
        if sys.version_info < (3, 12):
            raise SetupError('Python 3.12 or newer is needed.')
        main()
    except (SetupError, OSError, zipfile.BadZipFile) as e:
        code = 1
        say(T('Stopped: ', 'Abgebrochen: ') + str(e))
    except KeyboardInterrupt:
        code = 1
    sys.exit(code)
