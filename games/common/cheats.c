/* Cheats from the launcher: GOW_CHEATS=<letters>, h health, m magic, r rage, o red orbs.
 * The games call gow_cheats() every frame where they fill their display (games/patch_code.py).
 * Health is only topped up while there is some: pits, and scenes in which Kratos has to die, keep working. */
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <math.h>
#include <windows.h>
#include "ppu_memory.h"

#define ORBS 30000u   /* God of War 1 stores them in 16 bits */

static float f_read(uint32_t ea) { uint32_t w = vm_read32(ea); float f; memcpy(&f, &w, 4); return f; }
static void f_write(uint32_t ea, float f) { uint32_t w; memcpy(&w, &f, 4); vm_write32(ea, w); }
static void full(uint32_t now, uint32_t max, float from)
{
    const float i = f_read(now), m = f_read(max);
    if (m > 0.0f && m <= 10000.0f && i >= from && i < m) f_write(now, m);
}

/* Health bar: the enemy hit last (drawn in ps3kit, rsx_gowcol.h). Called before the new value is written. */
extern volatile float g_gow_enemy[2];
extern volatile unsigned long long g_gow_enemy_ms;
static uint32_t s_hero;
void gow_hit(int game, uint32_t creature, double after)
{
    const uint32_t now = creature + (game == 1 ? 0x164 : game == 2 ? 0x170 : 0x64), max = now + (game < 3 ? 4 : 12);
    static int show = -1;   /* GOW_LOG_HITS=1: report every change of a health value */
    if (show < 0) show = getenv("GOW_LOG_HITS") != NULL;
    if (show) fprintf(stderr, "[hits] %08X%s %g -> %g of %g\n", creature, creature == s_hero ? " Kratos" : "", f_read(now), after, f_read(max));
    if (!creature || !s_hero || creature == s_hero) return;
    const float m = f_read(max);
    if (!(after < f_read(now)) || !(m >= 2.0f) || m > 1e6f) return;   /* hits only, no barrels and crates with one point of health */
    g_gow_enemy[0] = after > 0.0 ? (float)after : 0.0f;
    g_gow_enemy[1] = m;
    g_gow_enemy_ms = GetTickCount64();
}

/* game 1, 2: a = creature, b = fixed block with Kratos' values. game 3 (Chains of Olympus), 4 (Ghost of Sparta): a = player, b = display. */
void gow_cheats(int game, uint32_t a, uint32_t b)
{
    static int l = -1, m, z, k;
    if (l < 0) {
        const char* e = getenv("GOW_CHEATS");
        if (!e) e = "";
        m = strchr(e, 'm') != NULL; z = strchr(e, 'r') != NULL; k = strchr(e, 'o') != NULL; l = strchr(e, 'h') != NULL;
        if (l || m || z || k) fprintf(stderr, "[cheats] health %d, magic %d, rage %d, orbs %d\n", l, m, z, k);
    }
    if (!a || !b) return;
    s_hero = game < 3 ? a : vm_read32(a + 0x68);
    if (!(l || m || z || k)) return;
    if (game == 1) {
        if (l) full(a + 0x164, a + 0x168, 0.01f);
        if (m) full(b + 0x3F0, b + 0x6E4, 0.0f);
        if (z) full(b + 0x3F8, b + 0x3F4, 0.0f);
        if (k && vm_read16(b + 0x3FC) < ORBS) vm_write16(b + 0x3FC, ORBS);
    } else if (game == 2) {
        if (l) full(a + 0x170, a + 0x174, 0.01f);
        if (m) full(b + 0x60, b + 0x4C4, 0.0f);
        if (z) full(b + 0x64, b + 0x4CC, 0.0f);
        if (k && vm_read32(b + 0x70) < ORBS) vm_write32(b + 0x70, ORBS);
    } else {
        const uint32_t creature = vm_read32(a + 0x68), magic = a + (game == 3 ? 0xD8 : 0xF4), orbs = a + (game == 3 ? 0xD4 : 0xF0);
        if (l && creature) full(creature + 0x64, creature + 0x70, 0.01f);
        if (m) full(magic, b + (game == 3 ? 0x84 : 0x94), 0.0f);
        if (k && vm_read32(orbs) < ORBS) vm_write32(orbs, ORBS);
    }
}

/* Field of view: GOW_FOV=<100..140> percent of the picture's width at the same distance. gow1/2: factor for the tangent,
 * Volume II: the new angle in degrees. */
double gow_fov(void)
{
    static double k;
    if (k == 0.0) { const char* e = getenv("GOW_FOV"); const int p = e ? atoi(e) : 100; k = (p < 100 ? 100 : p > 140 ? 140 : p) / 100.0; }
    return k;
}
double gow_fov_degrees(double degrees)
{
    const double k = gow_fov();
    return k == 1.0 || !(degrees > 1.0 && degrees < 150.0) ? degrees : (float)(atan(tan(degrees * (3.14159265358979 / 360.0)) * k) * (360.0 / 3.14159265358979));
}
