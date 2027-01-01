/* Symbols ps3kit expects from the game project. */
#include <stdint.h>
#include "spu_iojrn.h"

/* Hooks for Ascension's function recorder (host/spu/spu_fnrec.c): unused here. */
__declspec(thread) const spu_iojrn_ops *t_spu_iojrn;
const spu_iojrn_rt *g_spu_iojrn_rt;
volatile long long g_spu_skip_calls;

/* SPU_LL_STATS: spu_coherency.c defines this diagnostic only under _MSC_VER,
 * ppu_loader.cpp uses it under every Windows compiler. 0 = off. */
int g_spu_ll_stats = 0;
__declspec(thread) uint32_t g_spu_ll_hint;
