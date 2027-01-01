"""Changes the generated game code in the few places that cannot be reached from outside.
Usage: python games/patch_code.py <game> (build-game.ps1 does this before every build; running it twice is harmless)."""
import pathlib, sys

HEAD = 'extern "C" int gow_border(void); extern "C" void gow_cheats(int, uint32_t, uint32_t); extern "C" void gow_hit(int, uint32_t, double);'
HEAD2 = 'extern "C" double gow_fov(void); extern "C" double gow_fov_degrees(double);'
HEAD3 = 'extern "C" void gow_mash(void);'
PICTURE = [  # 720p mode: visible picture 1216x684 in 1280x720 (border for CRT televisions) -> whole picture
    ("ctx->gpr[0] = (int64_t)(int32_t)(0x4C0);\n        ctx->gpr[9] = (int64_t)(int32_t)(0x2AC);",
     "ctx->gpr[0] = (int64_t)(int32_t)(gow_border() ? 0x4C0 : 0x500);\n        ctx->gpr[9] = (int64_t)(int32_t)(gow_border() ? 0x2AC : 0x2D0);"),
]


def cheats(place, call):  # gow_cheats() where the game reads health, magic and orbs for its display
    return [(place, place + f"\n        gow_cheats({call});")]


def hit(head, game, register):  # enemy health bar: just before the game stores a creature's new health
    return [(head, f"gow_hit({game}, (uint32_t)ctx->gpr[{register}], ctx->fpr[{31 if game > 2 else 1}]);\n        " + head)]


def fov(place, changed):  # camera: a wider angle, just before the game computes the picture from it
    return [(place, changed)]


# Button mashing: the game takes a fixed part off the bar in every frame, so at 120 FPS it emptied twice as fast.
MASH = "ctx->lr = 0x000E85B0; func_001C3FF0(ctx); DRAIN_TRAMPOLINE(ctx);"   # the call returns the frame rate
MASH = [(MASH, MASH + " ctx->gpr[3] = 60;")]


def mash(place):  # tells games/common/mash.c that a mash prompt is running
    return [(place, "gow_mash(); " + place)]


def write_health(register, then):
    return f"{{ float ftmp = (float)ctx->fpr[31]; uint32_t tmp; memcpy(&tmp, &ftmp, 4); vm_write32(ctx->gpr[{register}] + 0x64, tmp); }}\n        {then}"


GAMES = {
    "gow1": PICTURE + MASH + mash("{ float ftmp = (float)ctx->fpr[13]; uint32_t tmp; memcpy(&tmp, &ftmp, 4); vm_write32(ctx->gpr[31] + 0x30, tmp); }\n        ctx->gpr[9] = vm_read16(ctx->gpr[11] + 0x34);") + cheats("ctx->gpr[26] = vm_read32(ctx->gpr[2] + -0x6700);\n        ctx->gpr[3] = ctx->gpr[9] | ctx->gpr[9];\n        ctx->gpr[10] = vm_read32(ctx->gpr[9] + 0x0);",
                          "1, (uint32_t)ctx->gpr[9], (uint32_t)ctx->gpr[26]")
    + hit("{ uint32_t tmp = vm_read32(ctx->gpr[2] + -0x6CEC); float ftmp; memcpy(&ftmp, &tmp, 4); ctx->fpr[13] = ftmp; }\n        { double a = ctx->fpr[1]; double b = ctx->fpr[13]; uint32_t cr_val = (a != a || b != b) ? 1 : (a < b) ? 8 : (a > b) ? 4 : 2; ctx->cr = (ctx->cr & ~(0xFu << 0)) | (cr_val << 0); }\n        { uint32_t tmp = vm_read32(ctx->gpr[3] + 0x168);", 1, 3)
    + fov("ctx->lr = 0x001A43CC; func_00235080(ctx); DRAIN_TRAMPOLINE(ctx);", "ctx->lr = 0x001A43CC; func_00235080(ctx); DRAIN_TRAMPOLINE(ctx); ctx->fpr[1] = (double)(float)(ctx->fpr[1] * gow_fov());"),
    "gow2": PICTURE + mash("ctx->lr = 0x0011D5D4; func_0008D23C(ctx);") + cheats("ctx->gpr[22] = vm_read32(ctx->gpr[2] + -0x69C8);\n        ctx->gpr[10] = (int64_t)(int32_t)(0);",
                          "2, (uint32_t)ctx->gpr[8], (uint32_t)ctx->gpr[26]")
    + hit("{ uint32_t tmp = vm_read32(ctx->gpr[2] + -0x6FAC); float ftmp; memcpy(&ftmp, &tmp, 4); ctx->fpr[13] = ftmp; }\n        { double a = ctx->fpr[1]; double b = ctx->fpr[13]; uint32_t cr_val = (a != a || b != b) ? 1 : (a < b) ? 8 : (a > b) ? 4 : 2; ctx->cr = (ctx->cr & ~(0xFu << 0)) | (cr_val << 0); }\n        { uint32_t tmp = vm_read32(ctx->gpr[3] + 0x174);", 2, 3)
    + fov("ctx->lr = 0x00299D9C; func_002EEF40(ctx); DRAIN_TRAMPOLINE(ctx);", "ctx->lr = 0x00299D9C; func_002EEF40(ctx); DRAIN_TRAMPOLINE(ctx); ctx->fpr[1] = (double)(float)(ctx->fpr[1] * gow_fov());"),
    "coo": mash("ctx->lr = 0x001362E0; func_0038E670(ctx);") + cheats("ctx->lr = 0x00150E44; func_00194F48(ctx); DRAIN_TRAMPOLINE(ctx);", "3, (uint32_t)ctx->gpr[31], (uint32_t)ctx->gpr[30]")
    + hit(write_health(28, "ctx->gpr[27] = vm_read32(ctx->gpr[1] + 0x74);\n        ctx->lr = 0x00050BC8;"), 3, 28)
    + fov("ctx->lr = 0x0020A6D4; func_0001FFA0(ctx);", "ctx->fpr[1] = gow_fov_degrees(ctx->fpr[1]); ctx->lr = 0x0020A6D4; func_0001FFA0(ctx);"),
    "gos": mash("ctx->lr = 0x001EA1B0; func_004EFB14(ctx);") + cheats("ctx->lr = 0x002179E0; func_00292D60(ctx); DRAIN_TRAMPOLINE(ctx);", "4, (uint32_t)ctx->gpr[29], (uint32_t)ctx->gpr[30]")
    + hit(write_health(22, "ctx->gpr[4] = ctx->gpr[29] | 0x0;\n        ctx->gpr[28] = vm_read32(ctx->gpr[1] + 0x74);\n        ctx->gpr[3] = ctx->gpr[30] | 0x0;\n        ctx->lr = 0x000584DC;"), 4, 22)
    + hit(write_health(27, "ctx->gpr[29] = vm_read32(ctx->gpr[29] + 0x0);"), 4, 27)
    + fov("ctx->lr = 0x0030A2A4; func_00020670(ctx);", "ctx->fpr[1] = gow_fov_degrees(ctx->fpr[1]); ctx->lr = 0x0030A2A4; func_00020670(ctx);"),
}

HEADS = (HEAD, HEAD2, HEAD3)


def original(file, changes):
    """The code as the translator wrote it. Every version starts from that, so changes may be altered or dropped later."""
    kept = file.with_suffix(".orig")
    if kept.exists():
        return kept.read_text("utf-8")
    text = file.read_text("utf-8")   # not changed yet, or by version 0.4.3 or older, which kept no original: taken back here
    for old, new in reversed(changes):
        text = text.replace(new, old)
    for head in HEADS:
        text = text.replace("\n" + head, "")
    return text


def main(src, changes):
    files = {file: original(file, changes) for file in sorted(src.glob("ppu_recomp_*.cpp"))}
    if any("gow_" in text for text in files.values()):   # changed by a version this one knows nothing about
        (src / "translated").unlink(missing_ok=True)
        sys.exit("The translated code comes from another version. Start the setup again, it translates the game anew.")
    results = dict(files)
    for old, new in changes:
        hits = [file for file, text in files.items() if old in text]
        if len(hits) != 1 or files[hits[0]].count(old) != 1:
            sys.exit(f"{src.parent.name}: place found {sum(t.count(old) for t in files.values())} times instead of once: {old[:80]}")
        results[hits[0]] = results[hits[0]].replace(old, new)
    for file, text in results.items():
        kept = file.with_suffix(".orig")
        if text == files[file]:
            kept.unlink(missing_ok=True)
        else:
            i = text.index("\nvoid func_")
            text = text[:i] + "".join("\n" + head for head in HEADS) + text[i:]
            if not kept.exists():
                kept.write_text(files[file], "utf-8", newline="\n")
        if file.read_text("utf-8") != text:   # an unchanged file keeps its date and is not compiled again
            file.write_text(text, "utf-8", newline="\n")


if __name__ == "__main__":
    main(pathlib.Path(__file__).parent / sys.argv[1] / "src", GAMES.get(sys.argv[1], []))
