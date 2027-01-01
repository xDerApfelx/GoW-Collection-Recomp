/* cellFiber (PPU) for Volume II: cooperative tasks, each on a guest stack of its own.
 * The version in ps3kit has a different interface from Sony's library and is
 * overridden here (ps3_hle_register_ctx takes precedence).
 * Every fiber runs as a Windows fiber on the thread that calls RunFibers. */
#include <windows.h>
#include <stdio.h>
#include <string.h>
#include "ppu_context.h"
#include "ppu_memory.h"

extern __thread ppu_context* g_active_ctx;
extern void (*g_ppu_thread_entry_trampoline)(ppu_context*);   /* starts guest code: cia = descriptor */
extern void ps3_hle_register_ctx(uint32_t nid, const char* name, void (*fn)(ppu_context*));

enum { INVAL = 0x80760002, NOMEM = 0x80760004, PERM = 0x80760009, NULLP = 0x80760011, ALIGN = 0x80760010 };
enum { EMPTY, READY, RUNNING, WAITING, DONE };

typedef struct {
    int state, signal;
    uint32_t sched, ea, prio, exit_cb, row;
    uint64_t exit_arg;
    LPVOID fiber, back;
    ppu_context ctx;
} Fiber;

static Fiber s_f[64];
static uint32_t s_row;
static SRWLOCK s_lock = SRWLOCK_INIT;
static __thread Fiber* t_current;

static VOID CALLBACK fiber_start(LPVOID p)
{
    Fiber* f = p;
    g_ppu_thread_entry_trampoline(&f->ctx);
    f->state = DONE;
    SwitchToFiber(f->back);
}

static Fiber* find(uint32_t ea)
{
    for (int i = 0; i < 64; i++) if (s_f[i].state != EMPTY && s_f[i].ea == ea) return &s_f[i];
    return NULL;
}

#define R(n) ((uint32_t)ctx->gpr[n])
#define END(v) do { ctx->gpr[3] = (uint64_t)(int64_t)(int32_t)(v); return; } while (0)

static void h_init(ppu_context* ctx) { END(0); }

/* Header as in the firmware: SDK version in the second word, the rest 0. */
static void attribute(ppu_context* ctx)
{
    if (!R(3)) END(NULLP);
    if (R(3) & 7) END(ALIGN);
    memset(vm_base + R(3), 0, 256);
    vm_write32(R(3) + 4, R(4));
    END(0);
}

static void h_init_sched(ppu_context* ctx)
{
    if (!R(3)) END(NULLP);
    if (R(3) & 127) END(ALIGN);
    memset(vm_base + R(3), 0, 512);
    END(0);
}

/* (scheduler, fiber, entry, u64 arg, priority, eaStack, sizeStack, attr) */
static void h_create(ppu_context* ctx)
{
    if (!R(3) || !R(4) || !R(5) || !R(8)) END(NULLP);
    if ((R(3) | R(4)) & 127) END(ALIGN);
    if (R(7) > 3 || R(9) < 0x1000) END(INVAL);
    AcquireSRWLockExclusive(&s_lock);
    Fiber* f = NULL;
    for (int i = 0; i < 64 && !f; i++) if (s_f[i].state == EMPTY) f = &s_f[i];
    if (f) {
        memset(f, 0, sizeof *f);
        f->sched = R(3); f->ea = R(4); f->prio = R(7); f->row = ++s_row;
        if (R(10)) { f->exit_cb = vm_read32(R(10) + 48); f->exit_arg = vm_read64(R(10) + 56); }
        f->ctx.gpr[1] = ((R(8) + R(9)) & ~15u) - 0x80;
        memset(vm_base + (uint32_t)f->ctx.gpr[1], 0, 0x80);   /* topmost frame, back link 0 */
        f->ctx.gpr[3] = ctx->gpr[6]; f->ctx.gpr[13] = ctx->gpr[13];
        f->ctx.cia = R(5);
        f->fiber = CreateFiberEx(64 * 1024, 4 * 1024 * 1024, FIBER_FLAG_FLOAT_SWITCH, fiber_start, f);
        f->state = f->fiber ? READY : EMPTY;
    }
    ReleaseSRWLockExclusive(&s_lock);
    fprintf(stderr, "[fiber] new 0x%08X: entry 0x%08X, stack 0x%08X+0x%X, priority %u\n", R(4), vm_read32(R(5)), R(8), R(9), R(7));
    END(f && f->fiber ? 0 : NOMEM);
}

/* Runs until no fiber of this scheduler is ready any more. */
static void h_run(ppu_context* ctx)
{
    const uint32_t sched = R(3);
    if (!sched) END(NULLP);
    if (sched & 127) END(ALIGN);
    if (t_current) END(PERM);
    LPVOID self = IsThreadAFiber() ? GetCurrentFiber() : ConvertThreadToFiberEx(NULL, FIBER_FLAG_FLOAT_SWITCH);
    for (;;) {
        AcquireSRWLockExclusive(&s_lock);
        Fiber* f = NULL;
        for (int i = 0; i < 64; i++) {
            Fiber* g = &s_f[i];
            if (g->state == READY && g->sched == sched &&
                (!f || g->prio < f->prio || (g->prio == f->prio && (int32_t)(g->row - f->row) < 0))) f = g;
        }
        if (f) f->state = RUNNING;
        ReleaseSRWLockExclusive(&s_lock);
        if (!f) break;
        f->back = self;
        f->ctx.thread_id = ctx->thread_id;
        ppu_context* before = g_active_ctx;
        g_active_ctx = &f->ctx;
        t_current = f;
        SwitchToFiber(f->fiber);
        t_current = NULL;
        g_active_ctx = before;
        if (f->state == DONE) {
            DeleteFiber(f->fiber);
            if (f->exit_cb) {
                ppu_context c = *ctx;   /* the callback runs on the caller's stack */
                c.gpr[1] = ctx->gpr[1] - 0x400; c.cia = f->exit_cb;
                c.gpr[3] = f->exit_arg; c.gpr[4] = f->ctx.gpr[3];
                g_ppu_thread_entry_trampoline(&c);
                g_active_ctx = before;
            }
            f->state = EMPTY;
        }
    }
    END(0);
}

static void h_wait_signal(ppu_context* ctx)
{
    Fiber* f = t_current;
    if (!f) END(PERM);
    AcquireSRWLockExclusive(&s_lock);
    const int da = f->signal;
    f->signal = 0;
    if (!da) f->state = WAITING;
    ReleaseSRWLockExclusive(&s_lock);
    if (!da) SwitchToFiber(f->back);
    END(0);
}

static void h_send_signal(ppu_context* ctx)
{
    if (!R(3)) END(NULLP);
    if (R(3) & 127) END(ALIGN);
    AcquireSRWLockExclusive(&s_lock);
    Fiber* f = find(R(3));
    const int wakes = f && f->state == WAITING;
    if (wakes) { f->state = READY; f->row = ++s_row; }
    else if (f) f->signal = 1;      /* the next WaitSignal returns at once */
    ReleaseSRWLockExclusive(&s_lock);
    if (R(4)) vm_write32(R(4), wakes);
    END(f ? 0 : INVAL);
}

__attribute__((constructor)) static void fiber_register(void)
{
    ps3_hle_register_ctx(0x55870804u, "_cellFiberPpuInitialize", h_init);
    ps3_hle_register_ctx(0x9E25C72Du, "_cellFiberPpuSchedulerAttributeInitialize", attribute);
    ps3_hle_register_ctx(0xC11F8056u, "_cellFiberPpuAttributeInitialize", attribute);
    ps3_hle_register_ctx(0xEE3B604Du, "cellFiberPpuInitializeScheduler", h_init_sched);
    ps3_hle_register_ctx(0x7C2F4034u, "cellFiberPpuCreateFiber", h_create);
    ps3_hle_register_ctx(0x12B1ACF0u, "cellFiberPpuRunFibers", h_run);
    ps3_hle_register_ctx(0x6C164B3Bu, "cellFiberPpuWaitSignal", h_wait_signal);
    ps3_hle_register_ctx(0x8AFB8356u, "cellFiberPpuSendSignal", h_send_signal);
}
