/* More than 60 frames per second in God of War 1 and 2.
 * Both games use "1 / frame rate" as the time per frame. The frame rate (50 or
 * 60 on the PS2) is in a variable; left alone, the game runs twice as fast at
 * PS3_VBLANK_HZ=120. Chains of Olympus and Ghost of Sparta measure real time
 * and need none of this. */
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include "ppu_memory.h"

#if FRAMERATE_ADDRESS
static DWORD WINAPI watcher(LPVOID p)
{
    const uint32_t goal = (uint32_t)(uintptr_t)p;
    for (int reported = 0;; Sleep(4)) {   /* the game sets the value at startup; after that, only watch over it */
        if (!vm_base || vm_read32(FRAMERATE_ADDRESS) != 60) continue;
        vm_write32(FRAMERATE_ADDRESS, goal);
        if (!reported++) fprintf(stderr, "[framerate] the game now uses %u frames per second\n", goal);
    }
}

__attribute__((constructor)) static void framerate_start(void)
{
    const char* e = getenv("PS3_VBLANK_HZ");
    const int hz = e ? atoi(e) : 0;
    if (hz > 60 && hz <= 240) CreateThread(NULL, 0, watcher, (void*)(uintptr_t)hz, 0, NULL);
}
#endif

/* GOW_BORDER=1: the original's black border (games/patch_code.py) */
int gow_border(void)
{
    const char* e = getenv("GOW_BORDER");
    return e && *e == '1';
}
