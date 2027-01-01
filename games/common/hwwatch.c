/* Debugging: GOW_HWWATCH=<guest address in hex> reports everything that writes this
 * 4-byte word, through the CPU's debug registers, including writes by the runtime
 * itself (memcpy and so on), which the SPU_WTRACE recorder does not see.
 * Output: [hww] new value, place in the program (rva, see <game>.map), callers.
 * GOW_HWWATCH_MAX=<n>: this many reports (400 by default)
 * GOW_HWWATCH_VAL=<hex>: only when this value results.
 * GOW_HWWATCH_FILE=<file>: the address is in the file and may change during the run. */
#include <windows.h>
#include <tlhelp32.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>

extern uint8_t* vm_base;
static uintptr_t s_target;
static uint32_t s_ea, s_val, s_have_val;
static char s_file[MAX_PATH];
static volatile LONG s_n, s_max = 400;

static LONG WINAPI hww_veh(EXCEPTION_POINTERS* ep)
{
    if (ep->ExceptionRecord->ExceptionCode != EXCEPTION_SINGLE_STEP || !(ep->ContextRecord->Dr6 & 1))
        return EXCEPTION_CONTINUE_SEARCH;
    ep->ContextRecord->Dr6 = 0;
    const uint32_t v = __builtin_bswap32(*(volatile uint32_t*)s_target);
    if ((!s_have_val || v == s_val) && InterlockedIncrement(&s_n) <= s_max) {
        const char* base = (const char*)GetModuleHandleA(NULL);
        void* fr[12];
        const int k = CaptureStackBackTrace(0, 12, fr, NULL);
        char line[512];
        int p = snprintf(line, sizeof line, "[hww] 0x%08X = 0x%08X rip rva 0x%llX tid %lu, callers:", s_ea, v,
                         (unsigned long long)((const char*)ep->ContextRecord->Rip - base), GetCurrentThreadId());
        for (int i = 0; i < k && p < (int)sizeof line - 20; i++)
            p += snprintf(line + p, sizeof line - p, " %llX", (unsigned long long)((const char*)fr[i] - base));
        fprintf(stderr, "%s\n", line);
    }
    return EXCEPTION_CONTINUE_EXECUTION;
}

static DWORD WINAPI hww_thread(LPVOID unused)
{
    (void)unused;
    static DWORD done[1024];
    int n = 0;
    while (!vm_base) Sleep(10);
    while (!s_ea) {
        FILE* f = fopen(s_file, "r"); unsigned a = 0;
        if (f) { if (fscanf(f, "%x", &a) == 1) s_ea = a & ~3u; fclose(f); }
        if (!s_ea) Sleep(50);
    }
    s_target = (uintptr_t)vm_base + s_ea;
    AddVectoredExceptionHandler(1, hww_veh);
    for (;; Sleep(50)) {   /* new threads appear all the time */
        if (s_file[0]) {
            FILE* f = fopen(s_file, "r"); unsigned a = 0;
            if (f) { if (fscanf(f, "%x", &a) == 1 && a && (a & ~3u) != s_ea) { s_ea = a & ~3u; s_target = (uintptr_t)vm_base + s_ea; n = 0; } fclose(f); }
        }
        HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
        THREADENTRY32 te = { .dwSize = sizeof te };
        if (snap == INVALID_HANDLE_VALUE) continue;
        for (BOOL ok = Thread32First(snap, &te); ok; ok = Thread32Next(snap, &te)) {
            if (te.th32OwnerProcessID != GetCurrentProcessId() || te.th32ThreadID == GetCurrentThreadId()) continue;
            int i = 0;
            while (i < n && done[i] != te.th32ThreadID) i++;
            if (i < n || n == 1024) continue;
            HANDLE t = OpenThread(THREAD_GET_CONTEXT | THREAD_SET_CONTEXT | THREAD_SUSPEND_RESUME, FALSE, te.th32ThreadID);
            if (!t) continue;
            if (SuspendThread(t) != (DWORD)-1) {
                CONTEXT c = { .ContextFlags = CONTEXT_DEBUG_REGISTERS };
                if (GetThreadContext(t, &c)) {
                    c.Dr0 = s_target;
                    c.Dr7 = (c.Dr7 & ~0xF0003ull) | 1u | (1u << 16) | (3u << 18);   /* Dr0: write, 4 bytes */
                    if (SetThreadContext(t, &c)) done[n++] = te.th32ThreadID;
                }
                ResumeThread(t);
            }
            CloseHandle(t);
        }
        CloseHandle(snap);
    }
}

/* GOW_DUMP_AT=<s>: after this many seconds (and once more 2 s later) print what
 * the game's threads and the SPUs are waiting for. */
extern void (*g_ps3_dump_threads_fn)(const char* label);
extern void spu_running_dump(const char* tag);
extern void spurs_dump_state(const char* tag);
extern volatile uint32_t g_gcm_fifo_drained_ea;
static uint32_t read_at(uint32_t ea) { return __builtin_bswap32(*(volatile uint32_t*)(vm_base + ea)); }
/* Memory lines: GOW_DUMP_EA=<ea>,<ea>,... 128 bytes each, and the graphics part's read position. */
static void line(const char* was, uint32_t ea)
{
    fprintf(stderr, "[gow] %s %08X:", was, ea);
    for (uint32_t i = 0; i < 128; i += 4) fprintf(stderr, "%s%08X", i % 32 ? " " : "\n[gow]    ", read_at((ea & ~3u) + i));
    fputc('\n', stderr);
}
static void lines(void)
{
    if (g_gcm_fifo_drained_ea) line("graphics reads at", g_gcm_fifo_drained_ea);
    char l[256];
    if (GetEnvironmentVariableA("GOW_DUMP_EA", l, sizeof l))
        for (char* t = strtok(l, ","); t; t = strtok(NULL, ",")) line("memory", (uint32_t)strtoul(t, NULL, 16));
}
static DWORD WINAPI dump_thread(LPVOID sec)
{
    Sleep((DWORD)(uintptr_t)sec * 1000);
    for (int i = 0; i < 4; i++, Sleep(1000)) {
        const char* tag = "gow";
        if (g_ps3_dump_threads_fn) g_ps3_dump_threads_fn(tag);
        spu_running_dump(tag);
        spurs_dump_state(tag);
        lines();
        fflush(stderr);
    }
    return 0;
}

__attribute__((constructor)) static void hww_init(void)
{
    char b[32];
    if (GetEnvironmentVariableA("GOW_DUMP_AT", b, sizeof b))
        CloseHandle(CreateThread(NULL, 0, dump_thread, (LPVOID)(uintptr_t)atoi(b), 0, NULL));
    if (!GetEnvironmentVariableA("GOW_HWWATCH", b, sizeof b) && !GetEnvironmentVariableA("GOW_HWWATCH_FILE", s_file, sizeof s_file)) return;
    if (!s_file[0]) s_ea = (uint32_t)strtoul(b, NULL, 16) & ~3u;
    if (GetEnvironmentVariableA("GOW_HWWATCH_VAL", b, sizeof b)) { s_val = (uint32_t)strtoul(b, NULL, 16); s_have_val = 1; }
    if (GetEnvironmentVariableA("GOW_HWWATCH_MAX", b, sizeof b)) s_max = atol(b);
    CloseHandle(CreateThread(NULL, 0, hww_thread, NULL, 0, NULL));
}
