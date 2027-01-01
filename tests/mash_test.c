/* Test for holding instead of mashing: clang tests/mash_test.c -o mash_test.exe, run by test_mash.py */
#include <assert.h>
#include <stdio.h>
#include "../games/common/mash.c"
unsigned (*ps3_pad_filter)(unsigned);
int main(void)
{
    unsigned last = 0; long long since = 0; int presses = 0, before = 0;
    for (long long t = 1000; t < 2000; t += 8) {           /* held for one second, prompt running */
        const int down = (gow_mash_pulse(0x8001, t, t, &last, &since) & 0x8000) != 0;
        presses += down && !before; before = down;
        assert(gow_mash_pulse(0x8001, t, t, &last, &since) & 1);   /* the other buttons stay */
    }
    printf("held 1 s: %d presses\n", presses); assert(presses >= 7 && presses <= 9);
    last = 0; since = 0;
    for (long long t = 1000; t < 2000; t += 8) assert(gow_mash_pulse(0x8000, t, 500, &last, &since) == 0x8000);   /* no prompt: untouched */
    last = 0; since = 0; before = 0; presses = 0;
    for (long long t = 1000; t < 2000; t += 8) { const unsigned own = t / 60 % 2 ? 0x8000 : 0; assert(gow_mash_pulse(own, t, t, &last, &since) == own); }   /* the player mashes: untouched */
    puts("ok"); return 0;
}
