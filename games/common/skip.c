/* Skipping movies, for all four games.
 * PS3_SKIP_MOVIES=1: always, 2: with START (on release, so that the press does not
 * reach the game and open the menu there), otherwise never.
 * Volume II asks skip_movie() from movie.c. God of War 1 and 2 have a player of
 * their own; its "sequence finished" field ends the movie like the real end does. */
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include "ppu_memory.h"

#define START 0x0008
extern unsigned ps3_pad_buttons(void);   /* ps3kit, cellPad.c */
extern void cellPad_poll(void);
static volatile ULONGLONG s_released;         /* when START was last released */
static int s_art;

int skip_movie(unsigned long long since_ms) { return s_art == 1 || (s_art == 2 && s_released > since_ms); }

static DWORD WINAPI watcher(LPVOID p)
{
    (void)p;
    int pressed = 0, off = 0;
#if MOVIE_ADDRESS
    ULONGLONG started_at = 0;
#endif
    for (;; Sleep(8)) {
        if (ps3_pad_buttons() & START) { pressed = 1; off = 0; }
        else if (pressed && ++off > 3) { pressed = 0; s_released = GetTickCount64(); }   /* a single dropout does not count */
#if MOVIE_ADDRESS   /* +608 finished pictures, +60C sequence finished, +MOVIE_STATE: 11 = playing */
        if (!vm_base) continue;
        if (vm_read32(MOVIE_ADDRESS + MOVIE_STATE) != 11) { started_at = 0; continue; }
        if (!started_at) started_at = GetTickCount64();
        cellPad_poll();   /* the game does not read the controller during a movie */
        if (vm_read32(MOVIE_ADDRESS + 0x608) > 4 && !vm_read8(MOVIE_ADDRESS + 0x60C) && skip_movie(started_at)) {
            vm_write8(MOVIE_ADDRESS + 0x60C, 1);
            fprintf(stderr, "[video] skipped\n");
        }
#endif
    }
}

__attribute__((constructor)) static void videos_start(void)
{
    const char* e = getenv("PS3_SKIP_MOVIES");
    s_art = e ? atoi(e) : 0;
    if (s_art == 1 || s_art == 2) CreateThread(NULL, 0, watcher, NULL, 0, NULL);
}
