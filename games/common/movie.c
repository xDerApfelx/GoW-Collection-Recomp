/* cellSail for Volume II: plays the PAMF movies (H.264 + ATRAC3plus, one audio
 * track per language) with ffmpeg. ps3kit's version is only a placeholder and is
 * overridden here; God of War 1 and 2 do not use these functions.
 *
 * One host thread per movie reads, demuxes and decodes. The game fetches picture
 * and sound itself (GetFrame); the clock is the sound it has fetched, so that the
 * mouth matches the voice. */
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "ppu_context.h"
#include "ppu_memory.h"
#include "codec/ffmpeg_runtime.h"
#include "codec/vdec_ffmpeg.h"

extern void (*g_ppu_thread_entry_trampoline)(ppu_context*);
extern __thread ppu_context* g_active_ctx;
extern void ps3_hle_register_ctx(uint32_t nid, const char* name, void (*fn)(ppu_context*));
extern int cellfs_translate_path(const char* ps3_path, char* host_buf, size_t buf_size);

#define R(n) ((uint32_t)ctx->gpr[n])
#define END(v) do { ctx->gpr[3] = (uint64_t)(int64_t)(int32_t)(v); return; } while (0)
enum { E_ARG = 0x80610701, E_STATE = 0x80610702, E_STREAM = 0x80610703, E_EMPTY = 0x80610705, E_MEMORY = 0x806107F0 };
enum { ST_BOOT = 1, ST_CLOSED, ST_OPENING, ST_OPENED, ST_STARTING, ST_RUNNING, ST_STOPPING, ST_CLOSING };
enum { EV_CALL = 2, EV_STATE = 3, EV_PAUSE = 7 };
enum { CALL_BOOT = 1, CALL_OPEN = 2, CALL_START = 10, CALL_STOP = 11 };
enum { SY_NEXT = 0x204, SY_REPEAT = 0x104, SY_NONE = 0x1C };   /* new picture / the same / none, each with a time state */

#define TRACKS 8
#define PICTURES 6
#define TICK 3003u            /* 29.97 frames a second in 90 kHz steps */
#define AUDIO_TARGET 24000        /* 0.5 s buffered per track */
#define AUDIO_MAX (1u << 18)    /* ring size in samples (5.4 s) */
#define AUDIO_BLOCK 256
#define AUDIO_SLOTS 16

typedef struct { uint8_t* rgba; uint64_t pts; } Picture;
typedef struct Unit { struct Unit* next; uint32_t n, pts; uint8_t d[]; } Unit;   /* one H.264 picture */
typedef struct {
    float* ring;              /* stereo, position = sample % AUDIO_MAX */
    uint64_t read, end;     /* samples since the movie began */
    int64_t lead;          /* > 0: this many samples still to drop */
    int started, in_use;
    AVCodecContext* c;
    uint8_t rest[8192]; uint32_t n_rest;
    uint32_t buffer, slot;   /* guest memory for handing data over */
} Track;
typedef struct { uint32_t ea, kind, player, idx, arg, cb[5]; int32_t w, h, coding; uint32_t picture[8]; int n_picture, cur; uint64_t pts; } Adapter;

typedef struct {
    int used;
    uint32_t ea, cb, arg, alloc, unused_space, alloc_arg;
    uint32_t audio_ea[TRACKS], picture_ea;
    char pfad[1024];
    int state, repeat, pause;
    SRWLOCK cs; CONDITION_VARIABLE cv;
    HANDLE thread; volatile LONG stop_request;
    /* from here on under cs */
    FILE* file; uint64_t begin, closing;   /* 90 kHz */
    int n_tracks, width, height, file_end, picture_end, done_reported, end_frames;
    unsigned long long since_ms;   /* start, for skipping with START */
    Track track[TRACKS];
    Picture q[PICTURES]; int q_first, q_n;
    uint64_t last_pts;
    double clock; LARGE_INTEGER clock_t; int clock_lief;
    uint32_t session, shown, late;
    /* the movie thread only */
    uint8_t* es; size_t es_n, es_cap, es_search;
    struct { size_t pos; uint32_t pts; } mark[64]; int n_mark;
    Unit *au_first, *au_last; int n_au;
    VdecFf* vdec; AVPacket* pkt; AVFrame* frm;
} Player;

static Player s_p[4];
static Adapter s_a[32];
static struct { uint32_t ea, alloc, unused_space, arg; } s_alloc[8];
static SRWLOCK s_lock = SRWLOCK_INIT;
static LARGE_INTEGER s_freq;

/* Calls a function of the game on the caller's stack. */
static uint32_t guest(ppu_context* ctx, uint32_t opd, uint64_t a, uint64_t b, uint64_t c, uint64_t d)
{
    if (!opd) return 0;
    ppu_context n;
    memset(&n, 0, sizeof n);
    n.gpr[1] = ((ctx->gpr[1] - 0x400) & ~(uint64_t)15);   /* below the red zone */
    vm_write64((uint32_t)n.gpr[1], 0);
    n.gpr[3] = a; n.gpr[4] = b; n.gpr[5] = c; n.gpr[6] = d;
    n.gpr[13] = ctx->gpr[13]; n.thread_id = ctx->thread_id; n.cia = opd;
    ppu_context* before = g_active_ctx;
    g_active_ctx = &n;
    g_ppu_thread_entry_trampoline(&n);
    g_active_ctx = before;
    return (uint32_t)n.gpr[3];
}

static void report(ppu_context* ctx, Player* p, uint32_t major, uint32_t minor, uint64_t a0, uint64_t a1)
{
    guest(ctx, p->cb, p->arg, ((uint64_t)major << 32) | minor, a0, a1);
}
static void state(ppu_context* ctx, Player* p, int z) { p->state = z; report(ctx, p, EV_STATE, 0, (uint64_t)z, 0); }

static Player* player(uint32_t ea)
{
    for (int i = 0; i < 4; i++) if (s_p[i].used && s_p[i].ea == ea) return &s_p[i];
    return NULL;
}
static Adapter* adapter(uint32_t ea)
{
    for (int i = 0; i < 32; i++) if (s_a[i].ea == ea) return &s_a[i];
    return NULL;
}

/* ---- movie thread: read, demux, decode ------------------------------------- */

static uint32_t be(const uint8_t* b, int n) { uint32_t v = 0; while (n--) v = v << 8 | *b++; return v; }

/* I420, limited range, BT.709 -> R G B A */
static void to_rgba(uint8_t* target, const VdecFfPicture* b)
{
    const int w = (int)b->width, h = (int)b->height, cw = (w + 1) / 2;
    const uint8_t *py = b->yuv, *pu = py + (size_t)w * h, *pv = pu + (size_t)cw * ((h + 1) / 2);
    for (int y = 0; y < h; y++) {
        const uint8_t *ly = py + (size_t)y * w, *lu = pu + (size_t)(y / 2) * cw, *lv = pv + (size_t)(y / 2) * cw;
        uint8_t* z = target + (size_t)y * w * 4;
        for (int x = 0; x < w; x++) {
            const int c = (ly[x] - 16) * 76309 + 32768, u = lu[x >> 1] - 128, v = lv[x >> 1] - 128;
            int r = (c + 117489 * v) >> 16, g = (c - 13954 * u - 34925 * v) >> 16, bl = (c + 138438 * u) >> 16;
            z[x * 4]     = (uint8_t)(r < 0 ? 0 : r > 255 ? 255 : r);
            z[x * 4 + 1] = (uint8_t)(g < 0 ? 0 : g > 255 ? 255 : g);
            z[x * 4 + 2] = (uint8_t)(bl < 0 ? 0 : bl > 255 ? 255 : bl);
            z[x * 4 + 3] = 255;
        }
    }
}

/* Queue a finished picture (display order); waits while the queue is full. */
static void picture_da(void* arg, const VdecFfPicture* b)
{
    Player* p = arg;
    AcquireSRWLockExclusive(&p->cs);
    while (p->q_n == PICTURES && !p->stop_request) SleepConditionVariableSRW(&p->cv, &p->cs, 100, 0);
    if (!p->stop_request && (int)b->width == p->width && (int)b->height == p->height) {
        Picture* z = &p->q[(p->q_first + p->q_n) % PICTURES];
        ReleaseSRWLockExclusive(&p->cs);
        to_rgba(z->rgba, b);
        AcquireSRWLockExclusive(&p->cs);
        /* Not every picture has a time stamp; in between, the fixed rate counts. */
        z->pts = b->token ? b->token : p->last_pts + TICK;
        p->last_pts = z->pts;
        p->q_n++;
    }
    ReleaseSRWLockExclusive(&p->cs);
    free(b->yuv);
}

static void picture_au(Player* p, size_t end)
{
    uint32_t pts = 0;
    int k = 0;
    while (k < p->n_mark && p->mark[k].pos == 0) pts = p->mark[k++].pts;
    memmove(p->mark, p->mark + k, (size_t)(p->n_mark - k) * sizeof p->mark[0]);
    p->n_mark -= k;
    Unit* u = malloc(sizeof *u + end);
    if (u) {
        u->next = NULL; u->n = (uint32_t)end; u->pts = pts; memcpy(u->d, p->es, end);
        if (p->au_last) p->au_last->next = u; else p->au_first = u;
        p->au_last = u; p->n_au++;
    }
    memmove(p->es, p->es + end, p->es_n - end);
    p->es_n -= end;
    /* A time stamp applies to the first picture that begins in its packet. */
    for (int i = 0; i < p->n_mark; i++) p->mark[i].pos = p->mark[i].pos > end ? p->mark[i].pos - end : 0;
}

/* Collect H.264 bytes; every unit begins with a delimiter (NAL 9). */
static void picture_data(Player* p, const uint8_t* d, size_t n, int has_pts, uint32_t pts)
{
    if (p->es_n + n > p->es_cap) {
        size_t cap = (p->es_n + n) * 2 + 65536;
        uint8_t* e = realloc(p->es, cap);
        if (!e) return;
        p->es = e; p->es_cap = cap;
    }
    if (has_pts && p->n_mark < 64) { p->mark[p->n_mark].pos = p->es_n; p->mark[p->n_mark++].pts = pts; }
    memcpy(p->es + p->es_n, d, n);
    p->es_n += n;
    while (p->es_search + 5 <= p->es_n && !p->stop_request) {
        const uint8_t* e = p->es + p->es_search;
        if (e[0] == 0 && e[1] == 0 && e[2] == 0 && e[3] == 1 && (e[4] & 31) == 9) {
            const size_t s = p->es_search;
            if (s) picture_au(p, s);
            p->es_search = 4;
        } else p->es_search++;
    }
}

static void decode_picture(Player* p, int show)
{
    Unit* u = p->au_first;
    if (!(p->au_first = u->next)) p->au_last = NULL;
    p->n_au--;
    if (show) vdec_ff_decode(p->vdec, u->d, u->n, u->pts, picture_da, p);
    free(u);
}

static void audio_frame(Player* p, Track* s, const uint8_t* d, uint32_t n, uint32_t cfg)
{
    const PS3FFmpeg* ff = ps3_ffmpeg_get();
    if (!ff) return;
    if (!s->c) {
        const AVCodec* k = ff->avcodec_find_decoder(AV_CODEC_ID_ATRAC3P);
        if (!k || !(s->c = ff->avcodec_alloc_context3(k))) return;
        s->c->sample_rate = 48000;
        s->c->block_align = (int)n;
        s->c->ch_layout.order = AV_CHANNEL_ORDER_NATIVE;
        s->c->ch_layout.nb_channels = ((cfg >> 10) & 7) == 1 ? 1 : 2;
        s->c->ch_layout.u.mask = s->c->ch_layout.nb_channels == 1 ? 4 : 3;
        s->c->thread_count = 1;
        if (ff->avcodec_open2(s->c, k, NULL) < 0) { ff->avcodec_free_context(&s->c); fprintf(stderr, "[movie] ATRAC3plus cannot be opened\n"); return; }
    }
    uint8_t buf[8192 + AV_INPUT_BUFFER_PADDING_SIZE];
    memcpy(buf, d, n); memset(buf + n, 0, AV_INPUT_BUFFER_PADDING_SIZE);
    p->pkt->data = buf; p->pkt->size = (int)n; p->pkt->pts = p->pkt->dts = AV_NOPTS_VALUE;
    int r = ff->avcodec_send_packet(s->c, p->pkt);
    p->pkt->data = NULL; p->pkt->size = 0;
    int da = r >= 0 && ff->avcodec_receive_frame(s->c, p->frm) >= 0 && p->frm->format == AV_SAMPLE_FMT_FLTP;
    const int amount = da ? p->frm->nb_samples : 2048;   /* damaged: silence, so that the time stays right */
    AcquireSRWLockExclusive(&p->cs);
    for (int i = 0; i < amount; i++) {
        if (s->lead > 0) { s->lead--; continue; }
        float* z = s->ring + (s->end % AUDIO_MAX) * 2;
        z[0] = da ? ((float*)p->frm->data[0])[i] : 0.f;
        z[1] = da ? ((float*)p->frm->data[p->frm->ch_layout.nb_channels > 1 ? 1 : 0])[i] : 0.f;
        s->end++;
    }
    /* A track nobody fetches loses its oldest samples. */
    if (s->end - s->read > AUDIO_MAX - 4096) s->read = s->end - (AUDIO_MAX - 4096);
    ReleaseSRWLockExclusive(&p->cs);
    if (da) ff->av_frame_unref(p->frm);
}

/* ATRAC3plus stream: 8 byte header (0F D0, settings), then one frame. */
static void audio_data(Player* p, Track* s, const uint8_t* d, size_t n, int has_pts, uint32_t pts)
{
    if (!s->started) {
        if (!has_pts) return;
        s->started = 1;
        s->lead = ((int64_t)p->begin - (int64_t)pts) * 48000 / 90000;
        if (s->lead < 0) {   /* sound begins later than the movie: silence before it */
            AcquireSRWLockExclusive(&p->cs);
            uint64_t v = (uint64_t)-s->lead; if (v > AUDIO_TARGET * 4) v = AUDIO_TARGET * 4;
            memset(s->ring, 0, (size_t)v * 8); s->end = v; s->lead = 0;
            ReleaseSRWLockExclusive(&p->cs);
        }
    }
    while (n) {
        size_t k = sizeof s->rest - s->n_rest; if (k > n) k = n;
        memcpy(s->rest + s->n_rest, d, k); s->n_rest += (uint32_t)k; d += k; n -= k;
        uint32_t o = 0;
        while (o + 8 <= s->n_rest) {
            if (s->rest[o] != 0x0F || s->rest[o + 1] != 0xD0) { o++; continue; }
            const uint32_t cfg = be(s->rest + o + 2, 2), len = ((cfg & 0x3FF) + 1) * 8;
            if (len > sizeof s->rest - 8) { o++; continue; }
            if (o + 8 + len > s->n_rest) break;
            audio_frame(p, s, s->rest + o + 8, len, cfg);
            o += 8 + len;
        }
        memmove(s->rest, s->rest + o, s->n_rest - o); s->n_rest -= o;
        if (s->n_rest == sizeof s->rest) s->n_rest = 0;
    }
}

/* Enough sound? Only the tracks the game fetches count (all at first). */
static int audio_enough(Player* p)
{
    int in_use = 0;
    for (int i = 0; i < p->n_tracks; i++) in_use |= p->track[i].in_use;
    for (int i = 0; i < p->n_tracks; i++)
        if ((!in_use || p->track[i].in_use) && p->track[i].end - p->track[i].read < AUDIO_TARGET) return 0;
    return 1;
}

static uint32_t time33(const uint8_t* x)
{
    return (uint32_t)(((uint64_t)(x[0] >> 1 & 7) << 30) | (uint32_t)x[1] << 22 | (uint32_t)(x[2] >> 1) << 15 | (uint32_t)x[3] << 7 | x[4] >> 1);
}

/* Reads one packet of the MPEG program stream. 0 = end of file. */
static int packet(Player* p, uint8_t* b)
{
    if (fread(b, 1, 4, p->file) != 4 || b[0] || b[1] || b[2] != 1) return 0;
    const int id = b[3];
    if (id == 0xB9) return 0;
    if (id == 0xBA) {
        if (fread(b, 1, 10, p->file) != 10) return 0;
        const int f = b[9] & 7;
        return !f || (int)fread(b, 1, (size_t)f, p->file) == f;
    }
    if (fread(b, 1, 2, p->file) != 2) return 0;
    const uint32_t n = be(b, 2);
    if (fread(b, 1, n, p->file) != n) return 0;
    if ((id != 0xE0 && id != 0xBD) || n < 3) return 1;
    uint32_t o = 3u + b[2];
    const int has = (b[1] & 0x80) && n >= 8;
    const uint32_t pts = has ? time33(b + 3) : 0;
    if (o > n) return 1;
    if (id == 0xE0) picture_data(p, b + o, n - o, has, pts);
    else if (n - o > 4 && b[o] < p->n_tracks) audio_data(p, &p->track[b[o]], b + o + 4, n - o - 4, has, pts);
    return 1;
}

static void from_start(Player* p)
{
    fseek(p->file, 2048, SEEK_SET);
    while (p->au_first) decode_picture(p, 0);
    vdec_ff_reset(p->vdec);
    p->es_n = p->es_search = 0; p->n_mark = 0;
    p->file_end = p->picture_end = p->done_reported = 0; p->end_frames = 0; p->since_ms = GetTickCount64();
    p->q_n = p->q_first = 0; p->last_pts = p->begin; p->clock = 0; p->clock_lief = 0;
    for (int i = 0; i < TRACKS; i++) { Track* s = &p->track[i]; s->read = s->end = 0; s->started = 0; s->lead = 0; s->n_rest = 0; }
}

static DWORD WINAPI movie_thread(LPVOID arg)
{
    Player* p = arg;
    uint8_t* b = malloc(65536 + 16);
    while (b && !p->stop_request) {
        AcquireSRWLockExclusive(&p->cs);
        const int dek = p->n_au && p->q_n <= PICTURES - 2;
        const int les = !p->file_end && (p->n_au < 15 || (p->n_au < 900 && !audio_enough(p)));
        const int off = p->file_end && !p->n_au && !p->picture_end;
        if (!dek && !les && !off) SleepConditionVariableSRW(&p->cv, &p->cs, 50, 0);
        ReleaseSRWLockExclusive(&p->cs);
        if (dek) decode_picture(p, 1);
        else if (les) {
            if (!packet(p, b)) {
                if (p->es_n) picture_au(p, p->es_n);
                AcquireSRWLockExclusive(&p->cs); p->file_end = 1; ReleaseSRWLockExclusive(&p->cs);
            }
        } else if (off) {
            vdec_ff_drain(p->vdec, picture_da, p);
            AcquireSRWLockExclusive(&p->cs); p->picture_end = 1; ReleaseSRWLockExclusive(&p->cs);
        }
    }
    free(b);
    return 0;
}

static void thread_off(Player* p)
{
    if (!p->thread) return;
    InterlockedExchange(&p->stop_request, 1);
    WakeAllConditionVariable(&p->cv);
    WaitForSingleObject(p->thread, INFINITE);
    CloseHandle(p->thread);
    p->thread = NULL;
}
static void thread_on(Player* p)
{
    p->stop_request = 0;
    p->thread = CreateThread(NULL, 0, movie_thread, p, 0, NULL);
}

static void clean_up(Player* p)
{
    const PS3FFmpeg* ff = ps3_ffmpeg_get();
    thread_off(p);
    while (p->au_first) decode_picture(p, 0);
    if (p->file) fclose(p->file);
    if (p->vdec) vdec_ff_close(p->vdec);
    for (int i = 0; i < PICTURES; i++) free(p->q[i].rgba);
    for (int i = 0; i < TRACKS; i++) { if (p->track[i].c) ff->avcodec_free_context(&p->track[i].c); free(p->track[i].ring); p->track[i].ring = NULL; }
    if (p->pkt) ff->av_packet_free(&p->pkt);
    if (p->frm) ff->av_frame_free(&p->frm);
    free(p->es);
    p->file = NULL; p->vdec = NULL; p->es = NULL; p->es_cap = 0;
    memset(p->q, 0, sizeof p->q);
}

static int open_movie(Player* p)
{
    char host[2048];
    const char* f = p->pfad;
    if (!strncmp(f, "x-cell-fs://", 12)) f += 12;
    if (cellfs_translate_path(f, host, sizeof host) < 0 || !(p->file = fopen(host, "rb"))) { fprintf(stderr, "[movie] not found: %s\n", f); return 0; }
    setvbuf(p->file, NULL, _IOFBF, 1 << 20);
    uint8_t k[2048];
    const PS3FFmpeg* ff = ps3_ffmpeg_get();
    if (fread(k, 1, sizeof k, p->file) != sizeof k || memcmp(k, "PAMF", 4) || !ff) { fprintf(stderr, "[movie] no PAMF, or ffmpeg is missing: %s\n", f); return 0; }
    p->begin  = (uint64_t)be(k + 0x56, 2) << 32 | be(k + 0x58, 4);
    p->closing = (uint64_t)be(k + 0x5C, 2) << 32 | be(k + 0x5E, 4);
    p->n_tracks = 0;
    for (uint32_t i = 0, n = be(k + 0x86, 2); i < n && 0x88 + 48 * (i + 1) <= sizeof k; i++) {
        const uint8_t* s = k + 0x88 + 48 * i;
        if (s[0] == 0x1B) { p->width = s[0x19] * 16; p->height = s[0x1B] * 16; }
        else if (s[0] == 0xDC && s[5] < TRACKS) p->n_tracks = s[5] + 1 > p->n_tracks ? s[5] + 1 : p->n_tracks;
    }
    if (!p->width || !p->height) { fprintf(stderr, "[movie] no H.264 picture: %s\n", f); return 0; }
    p->vdec = vdec_ff_open(1 /* CELL_VDEC_CODEC_TYPE_AVC */);
    p->pkt = ff->av_packet_alloc(); p->frm = ff->av_frame_alloc();
    if (!p->vdec || !p->pkt || !p->frm) return 0;
    for (int i = 0; i < PICTURES; i++) if (!(p->q[i].rgba = malloc((size_t)p->width * p->height * 4))) return 0;
    for (int i = 0; i < p->n_tracks; i++) if (!(p->track[i].ring = calloc(AUDIO_MAX, 8))) return 0;
    fprintf(stderr, "[movie] %s: %dx%d, %d audio tracks, %.1f s\n", f, p->width, p->height, p->n_tracks, (double)(p->closing - p->begin) / 90000);
    return 1;
}

/* ---- clock (seconds since the movie began), under cs ------------------------ */

static double now_since(const LARGE_INTEGER* t)
{
    LARGE_INTEGER n; QueryPerformanceCounter(&n);
    return (double)(n.QuadPart - t->QuadPart) / (double)s_freq.QuadPart;
}
/* Between two audio blocks the time runs on for a moment. If the sound stays away
 * longer (end of the track, no audio output), it runs by itself after 0.5 s. */
static double movie_clock(Player* p)
{
    if (!p->clock_lief) return 0;
    const double d = now_since(&p->clock_t);
    int audio_off = p->file_end;
    for (int i = 0; i < p->n_tracks; i++) if (p->track[i].in_use && p->track[i].end > p->track[i].read + AUDIO_BLOCK) audio_off = 0;
    if (p->pause) return p->clock;
    return p->clock + (audio_off || d < 0.05 ? d : d < 0.5 ? 0.05 : d - 0.45);
}
static void clock_stellen(Player* p, double t) { p->clock = t; QueryPerformanceCounter(&p->clock_t); p->clock_lief = 1; }

/* ---- functions for the game -------------------------------------------------- */

static void h_ok(ppu_context* ctx) { END(0); }

/* CellSailFuture: result of a job. Flag +8, result +12, user value +16. */
static void h_fut_init(ppu_context* ctx) { if (!R(3)) END(E_ARG); memset(vm_base + R(3), 0, 24); END(0); }
static void h_fut_reset(ppu_context* ctx) { if (!R(3)) END(E_ARG); vm_write32(R(3) + 8, 0); END(0); }
static void h_fut_set(ppu_context* ctx) { if (!R(3)) END(E_ARG); vm_write32(R(3) + 12, R(4)); vm_write32(R(3) + 8, 1); END(0); }
static void h_fut_get(ppu_context* ctx)
{
    const uint64_t grenze = ctx->gpr[4], t0 = GetTickCount64();
    while (!vm_read32(R(3) + 8)) {
        if (grenze && (GetTickCount64() - t0) * 1000 > grenze) END(0x8001000B);   /* ETIMEDOUT */
        Sleep(1);
    }
    if (R(5)) vm_write32(R(5), vm_read32(R(3) + 12));
    END(0);
}

static void h_alloc_init(ppu_context* ctx)
{
    static int n;
    if (!R(3) || !R(4)) END(E_ARG);
    vm_write32(R(3), R(4)); vm_write32(R(3) + 4, R(5));
    AcquireSRWLockExclusive(&s_lock);
    int i = 0;
    while (i < 8 && s_alloc[i].ea != R(3)) i++;
    if (i == 8) i = n++ & 7;
    s_alloc[i].ea = R(3); s_alloc[i].alloc = vm_read32(R(4)); s_alloc[i].unused_space = vm_read32(R(4) + 4); s_alloc[i].arg = R(5);
    ReleaseSRWLockExclusive(&s_lock);
    END(0);
}

/* (player, allocator, callback, arg, attribute, resource) */
static void h_init(ppu_context* ctx)
{
    if (!R(3) || !R(4) || !R(5)) END(E_ARG);
    QueryPerformanceFrequency(&s_freq);
    memset(vm_base + R(3), 0, 0x100);
    AcquireSRWLockExclusive(&s_lock);
    Player* p = player(R(3));
    for (int i = 0; i < 4 && !p; i++) if (!s_p[i].used) p = &s_p[i];
    if (p) {
        if (p->used) clean_up(p);
        memset(p, 0, sizeof *p);
        p->used = 1; p->ea = R(3); p->cb = R(5); p->arg = R(6);
        for (int i = 0; i < 8; i++) if (s_alloc[i].ea == R(4)) { p->alloc = s_alloc[i].alloc; p->unused_space = s_alloc[i].unused_space; p->alloc_arg = s_alloc[i].arg; }
    }
    ReleaseSRWLockExclusive(&s_lock);
    END(p ? 0 : E_MEMORY);
}

static void h_finalize(ppu_context* ctx)
{
    Player* p = player(R(3));
    if (!p) END(E_ARG);
    fprintf(stderr, "[movie] closed: %u pictures shown, %u skipped, at %.2f s\n", p->shown, p->late, movie_clock(p));
    AcquireSRWLockExclusive(&p->cs); p->state = 0; ReleaseSRWLockExclusive(&p->cs);
    clean_up(p);
    for (int i = 0; i < p->n_tracks; i++) if (p->track[i].buffer) guest(ctx, p->unused_space, p->alloc_arg, 128, p->track[i].buffer, 0);
    Adapter* a = adapter(p->picture_ea);
    if (a && a->n_picture) {
        const uint32_t pp = ((uint32_t)ctx->gpr[1] - 0x180) & ~15u;
        for (int i = 0; i < a->n_picture; i++) vm_write32(pp + 4 * i, a->picture[i]);
        a->n_picture = 0;
        guest(ctx, a->cb[4], a->arg, (uint64_t)3, pp, 0);
    }
    AcquireSRWLockExclusive(&s_lock);
    for (int i = 0; i < 32; i++) if (s_a[i].player == p->ea) s_a[i].player = 0;
    p->used = 0;
    ReleaseSRWLockExclusive(&s_lock);
    END(0);
}

static void adapter_init(ppu_context* ctx, uint32_t kind, int n_cb)
{
    if (!R(3) || !R(4)) END(E_ARG);
    AcquireSRWLockExclusive(&s_lock);
    Adapter* a = adapter(R(3));
    if (!a) a = adapter(0);
    if (a) {
        memset(a, 0, sizeof *a);
        a->ea = R(3); a->kind = kind; a->arg = R(5); a->cur = -1;
        for (int i = 0; i < n_cb; i++) a->cb[i] = vm_read32(R(4) + 4 * i);
    }
    ReleaseSRWLockExclusive(&s_lock);
    memset(vm_base + R(3), 0, 0x100);
    END(a ? 0 : E_MEMORY);
}
static void h_audio_init(ppu_context* ctx)  { adapter_init(ctx, 0, 3); }
static void h_picture_init(ppu_context* ctx) { adapter_init(ctx, 1, 5); }
static void h_adapter_end(ppu_context* ctx) { Adapter* a = adapter(R(3)); if (R(3) && a) memset(a, 0, sizeof *a); END(0); }

static void h_picture_wunsch(ppu_context* ctx)
{
    Adapter* a = adapter(R(3));
    if (!a || !R(4)) END(E_ARG);
    a->coding = (int8_t)vm_read8(R(4));
    if (a->coding != 1) { fprintf(stderr, "[movie] unexpected colour format %d\n", a->coding); END(E_ARG); }
    END(0);
}

static void h_set_audio(ppu_context* ctx)
{
    Player* p = player(R(3)); Adapter* a = adapter(R(5));
    if (!p || !a || R(4) >= TRACKS) END(E_ARG);
    a->player = p->ea; a->idx = R(4); p->audio_ea[R(4)] = a->ea;
    END(0);
}
static void h_set_picture(ppu_context* ctx)
{
    Player* p = player(R(3)); Adapter* a = adapter(R(5));
    if (!p || !a) END(E_ARG);
    a->player = p->ea; p->picture_ea = a->ea;
    END(0);
}

static void h_boot(ppu_context* ctx)
{
    Player* p = player(R(3)); const uint64_t nutzer = ctx->gpr[4];
    if (!p) END(E_ARG);
    state(ctx, p, ST_BOOT);
    state(ctx, p, ST_CLOSED);
    report(ctx, p, EV_CALL, CALL_BOOT, 0, nutzer);
    END(0);
}

/* (player, kind, info, uri, *descriptor): the player's address serves as descriptor. */
static void h_desc(ppu_context* ctx)
{
    Player* p = player(R(3));
    if (!p || !R(6) || !R(7)) END(E_ARG);
    if (R(4)) { fprintf(stderr, "[movie] unexpected file kind %u\n", R(4)); END(E_STREAM); }
    uint32_t i = 0;
    for (; i < sizeof p->pfad - 1 && (p->pfad[i] = (char)vm_read8(R(6) + i)); i++) ;
    p->pfad[i] = 0;
    vm_write32(R(7), p->ea);
    END(0);
}

static void h_open(ppu_context* ctx)
{
    Player* p = player(R(3)); const uint64_t nutzer = ctx->gpr[4];
    if (!p) END(E_ARG);
    state(ctx, p, ST_OPENING);
    Adapter* a = adapter(p->picture_ea);
    int ok = a && open_movie(p);
    if (ok) {
        const uint32_t pp = ((uint32_t)ctx->gpr[1] - 0x180) & ~15u, size = (uint32_t)(p->width * p->height * 4);
        for (int i = 0; i < 8; i++) vm_write32(pp + 4 * i, 0);
        const int n = (int)guest(ctx, a->cb[3], a->arg, size, 3, pp);
        a->n_picture = n > 0 ? (n < 8 ? n : 8) : 0;
        for (int i = 0; i < a->n_picture; i++) a->picture[i] = vm_read32(pp + 4 * i);
        a->w = p->width; a->h = p->height;
        ok = a->n_picture > 0 && a->picture[0];
        for (int i = 0; ok && i < p->n_tracks; i++) ok = !!(p->track[i].buffer = guest(ctx, p->alloc, p->alloc_arg, 128, AUDIO_SLOTS * AUDIO_BLOCK * 8, 0));
        if (!ok) fprintf(stderr, "[movie] no memory from the game (%d pictures)\n", n);
    }
    if (!ok) {
        clean_up(p);
        state(ctx, p, ST_CLOSED);
        report(ctx, p, EV_CALL, CALL_OPEN, E_STREAM, nutzer);
        END(E_STREAM);
    }
    p->session++;
    from_start(p);
    thread_on(p);
    state(ctx, p, ST_OPENED);
    report(ctx, p, EV_CALL, CALL_OPEN, 0, nutzer);
    END(0);
}

static void h_start(ppu_context* ctx)
{
    Player* p = player(R(3)); const uint64_t nutzer = ctx->gpr[5];
    if (!p) END(E_ARG);
    if (!p->file) END(E_STATE);
    if (p->state != ST_RUNNING) {
        state(ctx, p, ST_STARTING);
        /* Wait briefly until picture and sound are ready: the movie then starts without a stutter. */
        for (int i = 0; i < 1000; i++) {
            AcquireSRWLockExclusive(&p->cs);
            const int ready = p->picture_end || (p->q_n >= PICTURES - 1 && (p->file_end || audio_enough(p)));
            ReleaseSRWLockExclusive(&p->cs);
            if (ready) break;
            Sleep(1);
        }
        AcquireSRWLockExclusive(&p->cs); clock_stellen(p, 0); ReleaseSRWLockExclusive(&p->cs);
        state(ctx, p, ST_RUNNING);
    }
    report(ctx, p, EV_CALL, CALL_START, 0, nutzer);
    END(0);
}

static void h_stop(ppu_context* ctx)
{
    Player* p = player(R(3)); const uint64_t nutzer = ctx->gpr[4];
    if (!p) END(E_ARG);
    if (p->state == ST_RUNNING) {
        state(ctx, p, ST_STOPPING);
        thread_off(p);
        state(ctx, p, ST_OPENED);
    }
    report(ctx, p, EV_CALL, CALL_STOP, 0, nutzer);
    END(0);
}

static void h_wiederholen(ppu_context* ctx) { Player* p = player(R(3)); if (!p) END(E_ARG); p->repeat = (int)R(4); END(0); }
static void h_pause(ppu_context* ctx)
{
    Player* p = player(R(3)); const int an = !!R(4);
    if (!p) END(E_ARG);
    AcquireSRWLockExclusive(&p->cs);
    if (an != p->pause) { const double t = movie_clock(p); p->pause = an; if (p->clock_lief) clock_stellen(p, t); }
    ReleaseSRWLockExclusive(&p->cs);
    report(ctx, p, EV_PAUSE, 0, (uint64_t)an, 0);
    END(0);
}

/* Database = CellPamfReader; the game only asks it for the start and the end. */
#define PAMF_MARKE 0x474F5743u
static void h_db(ppu_context* ctx)
{
    Player* p = player(R(3));
    if (!p || !R(4) || R(5) < 0x80 || !p->file) END(E_ARG);
    memset(vm_base + R(4), 0, 0x80);
    vm_write32(R(4), PAMF_MARKE); vm_write64(R(4) + 8, p->begin); vm_write64(R(4) + 16, p->closing);
    END(0);
}
static void pamf_time(ppu_context* ctx, uint32_t o)
{
    if (!R(3) || !R(4) || vm_read32(R(3)) != PAMF_MARKE) END(0x80610501);   /* CELL_PAMF_ERROR_STREAM_NOT_FOUND */
    vm_write64(R(4), vm_read64(R(3) + o));   /* upper and lower word */
    END(0);
}
static void h_pamf_start(ppu_context* ctx) { pamf_time(ctx, 8); }
static void h_pamf_end(ppu_context* ctx)   { pamf_time(ctx, 16); }

/* Skipping (skip.c): after the first picture at the earliest. Endless loops (menu background) keep running. */
extern int skip_movie(unsigned long long since_ms);
static int ueberspringen(const Player* p) { return !p->repeat && p->shown && (p->end_frames || skip_movie(p->since_ms)); }

/* For this many frames after a skip the game is told the end time before the movie stands still: it removes its
 * subtitles by the movie's time alone. One left standing is later given back to the wrong memory, and the next
 * part of the level crashes. */
#define ENDBILDER 4

/* End of the movie: from the top (loop), or tell the game "open, standing still". */
static void end_pruefen(ppu_context* ctx, Player* p)
{
    AcquireSRWLockExclusive(&p->cs);
    const int off = p->state == ST_RUNNING && !p->done_reported &&
                    (p->end_frames > ENDBILDER ||
                     (p->picture_end && !p->q_n && movie_clock(p) >= (double)(p->last_pts + TICK - p->begin) / 90000));
    if (off) p->done_reported = 1;
    ReleaseSRWLockExclusive(&p->cs);
    if (!off) return;
    if (p->repeat) { thread_off(p); from_start(p); thread_on(p); clock_stellen(p, 0); return; }
    fprintf(stderr, "[movie] finished\n");
    state(ctx, p, ST_STOPPING);
    state(ctx, p, ST_OPENED);
}

static void info(uint32_t ea, uint32_t buffer, uint32_t session, uint32_t nr, uint32_t status, uint64_t pts)
{
    vm_write32(ea, buffer); vm_write32(ea + 4, session); vm_write32(ea + 8, nr); vm_write32(ea + 12, status); vm_write64(ea + 16, pts);
}

/* (adapter, *info): the newest picture that is due into the game's next buffer. */
static void h_picture_get(ppu_context* ctx)
{
    Adapter* a = adapter(R(3)); Player* p = a ? player(a->player) : NULL;
    const uint32_t target = R(4);
    if (!p || !target || !a->n_picture) END(E_ARG);
    if (p->state != ST_RUNNING) END(E_EMPTY);
    int new = 0;
    AcquireSRWLockExclusive(&p->cs);
    if (p->state != ST_RUNNING) { ReleaseSRWLockExclusive(&p->cs); END(E_EMPTY); }
    const uint64_t t = p->begin + (uint64_t)((movie_clock(p) + 0.008) * 90000);
    /* Several pictures due: show only the latest. */
    while (p->q_n > 1 && p->q[(p->q_first + 1) % PICTURES].pts <= t) { p->q_first = (p->q_first + 1) % PICTURES; p->q_n--; p->late++; }
    if (p->q_n && p->q[p->q_first].pts <= t) {
        Picture* b = &p->q[p->q_first];
        a->cur = (a->cur + 1) % a->n_picture;
        vm_memcpy_to(a->picture[a->cur], b->rgba, (size_t)a->w * a->h * 4);
        a->pts = b->pts;
        p->q_first = (p->q_first + 1) % PICTURES; p->q_n--; p->shown++;
        new = 1;
    }
    if (ueberspringen(p)) { a->pts = p->closing - TICK; p->end_frames++; }
    ReleaseSRWLockExclusive(&p->cs);
    WakeAllConditionVariable(&p->cv);
    end_pruefen(ctx, p);
    if (a->cur < 0) END(SY_NONE);
    const uint32_t st = new ? SY_NEXT : SY_REPEAT;
    info(target, a->picture[a->cur], p->session, p->shown, st, a->pts);
    END(st);
}

/* (adapter, samples, *info) */
static void h_audio_get(ppu_context* ctx)
{
    Adapter* a = adapter(R(3)); Player* p = a ? player(a->player) : NULL;
    const uint32_t n = R(4), target = R(5);
    if (!p || !target || n != AUDIO_BLOCK) END(E_ARG);
    if (p->state != ST_RUNNING || p->pause || (int)a->idx >= p->n_tracks) END(SY_NONE);
    float block[AUDIO_BLOCK * 2];
    uint64_t position = 0;
    AcquireSRWLockExclusive(&p->cs);
    Track* s = &p->track[a->idx];
    int da = 0;
    if (s->ring && p->state == ST_RUNNING) {
        s->in_use = 1;
        /* Not fetched for a long time (language changed): catch up with the current time. */
        const uint64_t goal = (uint64_t)(movie_clock(p) * 48000);
        if (goal > s->read + 12000) s->read = goal < s->end ? goal : s->end;
        const uint64_t rest = s->end - s->read;
        if (rest >= n || (p->file_end && rest)) {
            position = s->read;
            for (uint32_t i = 0; i < n; i++) for (int c = 0; c < 2; c++) block[i * 2 + c] = i < rest ? s->ring[((s->read + i) % AUDIO_MAX) * 2 + c] : 0.f;
            s->read += rest < n ? rest : n;
            da = 1;
            if ((double)position / 48000 > p->clock) clock_stellen(p, (double)position / 48000);
        }
    }
    ReleaseSRWLockExclusive(&p->cs);
    WakeAllConditionVariable(&p->cv);
    if (!da) END(SY_NONE);
    const uint32_t buffer = s->buffer + (s->slot++ % AUDIO_SLOTS) * AUDIO_BLOCK * 8;
    for (int i = 0; i < AUDIO_BLOCK * 2; i++) { union { float f; uint32_t u; } w = { block[i] }; vm_write32(buffer + 4 * i, w.u); }
    info(target, buffer, p->session, s->slot, SY_NEXT, p->begin + position * 90000 / 48000);
    END(SY_NEXT);
}

/* PTS -> microseconds since the movie began */
static void h_pts(ppu_context* ctx)
{
    Adapter* a = adapter(R(3)); Player* p = a ? player(a->player) : NULL;
    if (!p || !R(5)) END(E_ARG);
    const uint64_t pts = ctx->gpr[4];
    vm_write64(R(5), pts > p->begin ? (pts - p->begin) * 100 / 9 : 0);
    END(0);
}

static void h_picture_format(ppu_context* ctx)
{
    Adapter* a = adapter(R(3)); const uint32_t f = R(4);
    if (!a || !f) END(E_ARG);
    memset(vm_base + f, 0xFF, 32);
    vm_write8(f, 1); vm_write8(f + 1, 0); vm_write8(f + 2, 8); vm_write8(f + 3, 3);   /* RGBA, progressive, 8 bits, 29.97 Hz */
    vm_write16(f + 4, (uint16_t)a->w); vm_write16(f + 6, (uint16_t)a->h);
    vm_write32(f + 8, (uint32_t)a->w * 4); vm_write32(f + 12, 255);
    vm_write8(f + 16, 1); vm_write8(f + 17, 1); vm_write8(f + 18, 0);
    END(0);
}
static void h_audio_format(ppu_context* ctx)
{
    const uint32_t f = R(4);
    if (!adapter(R(3)) || !f) END(E_ARG);
    memset(vm_base + f, 0xFF, 24);
    vm_write8(f, 1); vm_write8(f + 1, 2); vm_write16(f + 2, AUDIO_BLOCK); vm_write32(f + 4, 48000); vm_write32(f + 8, 2);   /* float, stereo */
    END(0);
}

__attribute__((constructor)) static void movie_anmelden(void)
{
#define A(nid, name, fn) ps3_hle_register_ctx(nid##u, name, fn)
    A(0x4CC54F8E, "cellSailFutureInitialize", h_fut_init);
    A(0x9553AF65, "cellSailFutureFinalize", h_ok);
    A(0x0C4CB439, "cellSailFutureReset", h_fut_reset);
    A(0xA37FED15, "cellSailFutureSet", h_fut_set);
    A(0x3A2D806C, "cellSailFutureGet", h_fut_get);
    A(0x346EBBA3, "cellSailMemAllocatorInitialize", h_alloc_init);
    A(0x23654375, "cellSailPlayerInitialize2", h_init);
    A(0x18B4629D, "cellSailPlayerFinalize", h_finalize);
    A(0x5F7C7A6F, "cellSailPlayerSetParameter", h_ok);
    A(0x1139A206, "cellSailPlayerSetSoundAdapter", h_set_audio);
    A(0x18BCD21B, "cellSailPlayerSetGraphicsAdapter", h_set_picture);
    A(0xBDF21B0F, "cellSailPlayerBoot", h_boot);
    A(0xD7938B8D, "cellSailPlayerCreateDescriptor", h_desc);
    A(0x7C8DFF3B, "cellSailPlayerAddDescriptor", h_ok);
    A(0xFC839BD4, "cellSailPlayerDestroyDescriptor", h_ok);
    A(0x34ECC1B9, "cellSailPlayerOpenStream", h_open);
    A(0xE535B0D3, "cellSailPlayerStart", h_start);
    A(0xEBA8D4EC, "cellSailPlayerStop", h_stop);
    A(0xFC5BAF8A, "cellSailPlayerSetRepeatMode", h_wiederholen);
    A(0xD1D55A90, "cellSailPlayerSetPaused", h_pause);
    A(0x0ABB318B, "cellSailDescriptorCreateDatabase", h_db);
    A(0x28336E89, "cellSailDescriptorDestroyDatabase", h_ok);
    A(0x4DE501B1, "cellPamfReaderGetPresentationStartTime", h_pamf_start);
    A(0xF61609D6, "cellPamfReaderGetPresentationEndTime", h_pamf_end);
    A(0x3D0D3B72, "cellSailSoundAdapterInitialize", h_audio_init);
    A(0xD1462438, "cellSailSoundAdapterFinalize", h_adapter_end);
    A(0x1C9D5E5A, "cellSailSoundAdapterSetPreferredFormat", h_ok);
    A(0xF25F197D, "cellSailSoundAdapterGetFormat", h_audio_format);
    A(0x7EB8D6B5, "cellSailSoundAdapterGetFrame", h_audio_get);
    A(0x4AE979DF, "cellSailSoundAdapterPtsToTimePosition", h_pts);
    A(0xEEC22809, "cellSailSoundAdapterUpdateAvSync", h_ok);
    A(0x1C983864, "cellSailGraphicsAdapterInitialize", h_picture_init);
    A(0x76488BB1, "cellSailGraphicsAdapterFinalize", h_adapter_end);
    A(0x2E3CCB5E, "cellSailGraphicsAdapterSetPreferredFormat", h_picture_wunsch);
    A(0xFFD58AA4, "cellSailGraphicsAdapterGetFormat", h_picture_format);
    A(0x0247C69E, "cellSailGraphicsAdapterGetFrame", h_picture_get);
    A(0x1872331B, "cellSailGraphicsAdapterPtsToTimePosition", h_pts);
    A(0x44A20E79, "cellSailGraphicsAdapterUpdateAvSync", h_ok);
}
