/* GOW_HOLD_MASH=1: holding a button counts as mashing it.
 * While a mash prompt runs, the game calls gow_mash() once per frame
 * (games/patch_code.py). A button held for a quarter of a second is then let go
 * and pressed again ten times per second. Outside of prompts nothing changes. */
#include <windows.h>
#include <stdlib.h>

extern unsigned (*ps3_pad_filter)(unsigned buttons);   /* cellPad.c: sees the pressed buttons before the game does */
static volatile LONG64 s_prompt;                       /* when a prompt last ran */

void gow_mash(void) { InterlockedExchange64(&s_prompt, (LONG64)GetTickCount64()); }

/* The buttons the game gets. Only L1, L2, R1, R2 and the four symbols (high byte) are mashed. */
unsigned gow_mash_pulse(unsigned buttons, long long now, long long prompt, unsigned* last, long long* since)
{
    const unsigned b = buttons & 0xFF00;
    if (b != *last) { *last = b; *since = now; }
    const long long held = now - *since;
    return b && now - prompt < 100 && held >= 250 && held / 50 % 2 ? buttons & ~0xFF00u : buttons;
}

static unsigned filter(unsigned buttons)
{
    static unsigned last; static long long since;   /* only the game's pad thread comes here */
    return gow_mash_pulse(buttons, (long long)GetTickCount64(), s_prompt, &last, &since);
}

__attribute__((constructor)) static void mash_start(void)
{
    const char* e = getenv("GOW_HOLD_MASH");
    if (e && *e == '1') ps3_pad_filter = filter;
}
