/* Functions only Volume II (Chains of Olympus, Ghost of Sparta) needs. */
#include <windows.h>
#include <math.h>
#include <stdio.h>
#include <string.h>
#include "ppu_context.h"
#include "ppu_memory.h"

extern void ps3_hle_register_ctx(uint32_t nid, const char* name, void (*fn)(ppu_context*));
extern uint64_t cellGcmGetLastFlipTime(void);   /* ps3kit: nanoseconds */

#define R(n) ((uint32_t)ctx->gpr[n])
#define END(v) do { ctx->gpr[3] = (uint64_t)(int64_t)(int32_t)(v); return; } while (0)

/* The PS3 reports both times in microseconds (the game uses 500000 = 0.5 s). */
static void h_flip_time(ppu_context* ctx) { ctx->gpr[3] = cellGcmGetLastFlipTime() / 1000; }

static void h_ok(ppu_context* ctx) { END(0); }

static void h_picture_size(ppu_context* ctx) { END(0x8002B228); }   /* CELL_VIDEO_OUT_ERROR_VALUE_IS_NOT_SET */

/* Writes a block (256 samples) to the audio output. Only the movie player of both
 * games uses this, with an output of its own and one block per wake-up. Our mixer
 * often wakes it twice in quick succession; so a write position of our own counts
 * on, instead of always taking "the next" block. */
static void mix(ppu_context* ctx, uint32_t samples, int channels)
{
    extern int32_t cellAudioGetPortConfig(uint32_t, void*);
    const uint32_t port = R(3), source = R(4);
    if (port >= 8 || !source || (source & 3) || samples != 256) END(0x80310704);   /* CELL_AUDIO_ERROR_PARAM */
    const uint32_t cfg = (uint32_t)ctx->gpr[1] - 0x100;   /* below the stack: nothing alive is there */
    if (cellAudioGetPortConfig(port, (void*)(uintptr_t)cfg)) END(0);
    const uint32_t read = vm_read32(cfg), n = (uint32_t)vm_read64(cfg + 8), blocks = (uint32_t)vm_read64(cfg + 16), buffer = vm_read32(cfg + 28);
    if (!n || !blocks || !buffer) END(0);
    static struct { uint32_t buffer, position; } s_write[8];
    const uint32_t now = (uint32_t)(vm_read64(read) % blocks);
    uint32_t vor = (s_write[port].position + 1 + blocks - now) % blocks;   /* distance to the reader */
    if (s_write[port].buffer != buffer || vor < 1 || vor > 4) vor = 2;       /* the beginning, or out of step */
    s_write[port].buffer = buffer;
    s_write[port].position = (now + vor) % blocks;
    const uint32_t target = buffer + s_write[port].position * 256 * n * 4;
    memset(vm_base + target, 0, 256 * n * 4);
    float v = (float)ctx->fpr[1];
    v = isfinite(v) ? fminf(fmaxf(v, -16.f), 16.f) : 0.f;
    const int k = channels ? channels : (int)n;
    for (uint32_t i = 0; i < 256; i++) for (int c = 0; c < k && c < (int)n; c++) {
        union { uint32_t u; float f; } a = { vm_read32(source + (i * k + c) * 4) };
        a.f *= v;
        vm_write32(target + (i * n + c) * 4, a.u);
    }
    END(0);
}
static void h_add(ppu_context* ctx)  { mix(ctx, R(5), 0); }
static void h_add2(ppu_context* ctx) { mix(ctx, R(5), 2); }
static void h_add6(ppu_context* ctx) { mix(ctx, 256, 6); }

__attribute__((constructor)) static void volume2_register(void)
{
    ps3_hle_register_ctx(0x63387071u, "cellGcmGetLastFlipTime", h_flip_time);
    ps3_hle_register_ctx(0x23AE55A3u, "cellGcmGetLastSecondVTime", h_flip_time);
    ps3_hle_register_ctx(0x82275C1Cu, "cellSpursAttributeSetMemoryContainerForSpuThread", h_ok);
    ps3_hle_register_ctx(0xFAA275A4u, "cellVideoOutGetScreenSize", h_picture_size);
    ps3_hle_register_ctx(0xDAB029AAu, "cellAudioAddData", h_add);
    ps3_hle_register_ctx(0x9E4B1DB8u, "cellAudioAdd2chData", h_add2);
    ps3_hle_register_ctx(0x832DF17Eu, "cellAudioAdd6chData", h_add6);
}
