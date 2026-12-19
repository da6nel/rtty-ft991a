/* rttyeng.c — see rttyeng.h. The DSP chain and the decoder settings are
 * IonoTTY's mac/engine.c (OK2ZAW); the engine is an object here, so the
 * test bench can run several, and each character gets its time.
 * GPL-3.0-or-later. */
#include "rttyeng.h"

#include <math.h>
#include <stdint.h>
#include <stdlib.h>
#include <string.h>

#include "ionotty/core/front.h"
#include "ionotty/core/spectrum.h"
#include "ionotty/core/tx.h"
#ifdef IONOTTY_DEEP
#include "ionotty/core/deep.h"
#endif

#ifdef _WIN32
#include <windows.h>
typedef CRITICAL_SECTION Lock;
static void lock_init(Lock *l) { InitializeCriticalSection(l); }
static void lock_free(Lock *l) { DeleteCriticalSection(l); }
static void lock(Lock *l) { EnterCriticalSection(l); }
static void unlock(Lock *l) { LeaveCriticalSection(l); }
static void sleep_ms(int ms) { Sleep((DWORD)ms); }
typedef HANDLE Thread;
#else
#include <pthread.h>
#include <unistd.h>
typedef pthread_mutex_t Lock;
static void lock_init(Lock *l) { pthread_mutex_init(l, NULL); }
static void lock_free(Lock *l) { pthread_mutex_destroy(l); }
static void lock(Lock *l) { pthread_mutex_lock(l); }
static void unlock(Lock *l) { pthread_mutex_unlock(l); }
static void sleep_ms(int ms) { usleep((useconds_t)ms * 1000); }
typedef pthread_t Thread;
#endif

#define RING_N 8192
#define CHUNK  256            /* ≈ 23 ms: the time resolution of A and B  */

struct Reng {
  Lock       lk;
  RengParams P;
  Front     *front;
  RttyDec   *dec[2];
  Spectrum  *spec;
  float      bins[RENG_SPEC_BINS];
  int        bins_new;
  RengChar   ring[RENG_NDEC][RING_N];
  unsigned   head[RENG_NDEC], tail[RENG_NDEC];
  int64_t    nin;             /* samples pushed                            */
  float      peak;
  int        tx;
  int        deep_state;
#ifdef IONOTTY_DEEP
  DeepDec   *deep;
  unsigned   deep_gen;
  int64_t    deep_t0;         /* nin when deep was made                     */
  int        deep_rev;        /* polarity decoder C runs with               */
  int64_t    flip_since;      /* A elected the other polarity since (nin), -1 */
  float     *win;
  RttyChar   dout[1024];
  int64_t    dts[1024];
#endif
  int        threaded;
  volatile int quit;
  int        have_thread;
  Thread     th;
};

static double capture_hz(const RengParams *p) { return p->afc ? 60.0 : 20.0; }

static void ring_put(Reng *e, int k, const RengChar *c) {
  unsigned next = (e->head[k] + 1) % RING_N;
  if (next == e->tail[k]) return;
  e->ring[k][e->head[k]] = *c;
  e->head[k] = next;
}

/* A and B may hand over several characters at once (after acquiring a
 * station, the sync decoder reads the buffered start again): those were
 * sent one after the other, so each gets its own time, a character apart. */
static void put_chars(Reng *e, int k, const RttyChar *in, int n, double t) {
  const double cs = (6.0 + 1.5) / (e->P.baud > 1 ? e->P.baud : 45.45);
  for (int i = 0; i < n; i++) {
    RengChar c;
    c.c = in[i].c;
    c.code = in[i].code;
    c.fig = in[i].fig;
    c.conf = in[i].conf;
    memcpy(c.llr, in[i].llr, sizeof c.llr);
    c.t = t - (n - 1 - i) * cs;
    ring_put(e, k, &c);
  }
}

static void rebuild_locked(Reng *e) {
  const RengParams *P = &e->P;
  if (e->front) front_free(e->front);
  for (int i = 0; i < 2; i++) if (e->dec[i]) { rtty_free(e->dec[i]); e->dec[i] = NULL; }
  const double shift = fabs(P->space - P->mark);
  e->front = front_new(RENG_FS, P->mark, P->space, front_min_rate(shift, capture_hz(P)));
  RttyParams p;
  memset(&p, 0, sizeof p);
  /* decoder A: ML slicer, sync (IonoTTY's settings) */
  p.tuned = 1;
  p.afc = P->afc;
  p.sync = 1;
  p.ml = 1;
  p.sq_llr = 5.0;
  p.sq_q = 2.5;
  p.rate = front_out_rate(e->front);
  p.baud = P->baud;
  p.shift = shift;
  p.capture_hz = capture_hz(P);
  p.uos = P->uos;
  p.raw = 1;
  p.rev = P->rev;
  e->dec[0] = rtty_new(&p);
  /* decoder B: ATC slicer, Bayes timing */
  p.ml = 0;
  p.bayes = 1;
  p.sq_llr = 2.0;
  e->dec[1] = rtty_new(&p);
  e->deep_state = 0;
#ifdef IONOTTY_DEEP
  if (e->deep) deep_free(e->deep);
  e->deep = NULL;
  e->deep_gen++;
  if (P->deep_on) {
    if (deep_net_error()) e->deep_state = 3;
    else if (fabs(P->baud - 45.45) > 3.0 || fabs(shift - 170.0) > 15.0) e->deep_state = 2;
    else {
      e->deep = deep_new(RENG_FS, P->mark, P->space, P->rev, P->deep_lowcpu ? 2.0 : 0.5);
      e->deep_rev = P->rev;
      e->flip_since = -1;
      if (e->deep) deep_set_window(e->deep, P->deep_lowcpu ? 8.0 : 6.0, 0.5);
      e->deep_t0 = e->nin;
      e->deep_state = e->deep ? 1 : 3;
    }
  }
#endif
}

#ifdef IONOTTY_DEEP
/* Decoder C has no polarity detection of its own: A runs both polarities and
 * elects one. When A has held the other polarity for 2 s with the squelch
 * open, C is rebuilt with it (RTTY FT-991A Edition: REV set wrongly gave C,
 * and with it the vote, pure garbage). */
static void deep_follow_polarity(Reng *e, const RttyStatus *as) {
  if (!e->deep) return;
  if (!as->acquired || !as->sq_open || (as->reversed != 0) == (e->deep_rev != 0)) { e->flip_since = -1; return; }
  if (e->flip_since < 0) { e->flip_since = e->nin; return; }
  if (e->nin - e->flip_since < 2 * RENG_FS) return;
  const RengParams *P = &e->P;
  deep_free(e->deep);
  e->deep_rev = as->reversed != 0;
  e->deep = deep_new(RENG_FS, P->mark, P->space, e->deep_rev, P->deep_lowcpu ? 2.0 : 0.5);
  if (e->deep) deep_set_window(e->deep, P->deep_lowcpu ? 8.0 : 6.0, 0.5);
  e->deep_gen++;
  e->deep_t0 = e->nin;
  e->deep_state = e->deep ? 1 : 3;
  e->flip_since = -1;
}
#endif

/* one window of decoder C, if one is due; 1 = ran */
static int deep_step(Reng *e) {
#ifdef IONOTTY_DEEP
  int64_t start; uint32_t idx; unsigned gen = 0; int got = 0, wl = 0; int64_t t0 = 0;
  lock(&e->lk);
  if (e->deep && deep_take(e->deep, e->win, &start, &idx)) {
    got = 1; gen = e->deep_gen; wl = deep_window_len(e->deep); t0 = e->deep_t0;
  }
  unlock(&e->lk);
  if (!got) return 0;
  DeepTokens *t = deep_infer(e->win, wl, start, idx);
  if (!t) return 1;
  RttyChar *out = e->dout;
  int64_t *ts = e->dts;
  lock(&e->lk);
  if (e->deep && gen == e->deep_gen) {
    const int nc = deep_merge_ts(e->deep, start, t, 0.0, out, ts, 1024);
    for (int i = 0; i < nc; i++) {
      RengChar c;
      memset(&c, 0, sizeof c);
      c.c = out[i].c; c.code = out[i].code; c.fig = out[i].fig; c.conf = out[i].conf;
      c.t = (double)t0 / RENG_FS + (double)ts[i] / DEEP_RATE;
      ring_put(e, 2, &c);
    }
  }
  unlock(&e->lk);
  deep_tokens_free(t);
  return 1;
#else
  (void)e;
  return 0;
#endif
}

#ifdef _WIN32
static DWORD WINAPI deep_thread(LPVOID arg)
#else
static void *deep_thread(void *arg)
#endif
{
  Reng *e = (Reng *)arg;
  while (!e->quit)
    if (!deep_step(e)) sleep_ms(40);
  return 0;
}

RENG_API void reng_default_params(RengParams *p) {
  memset(p, 0, sizeof *p);
  p->mark = 2125; p->space = 2295; p->baud = 45.45;
  p->afc = 1; p->uos = 1; p->deep_on = 1;
}

RENG_API Reng *reng_new(int threaded) {
  Reng *e = calloc(1, sizeof *e);
  if (!e) return NULL;
  lock_init(&e->lk);
  reng_default_params(&e->P);
  e->spec = spectrum_new(RENG_FS);
#ifdef IONOTTY_DEEP
  e->win = malloc(sizeof(float) * DEEP_WINDOW);
#endif
  rebuild_locked(e);
  e->threaded = threaded;
  if (threaded) {
#ifdef _WIN32
    e->th = CreateThread(NULL, 0, deep_thread, e, 0, NULL);
    e->have_thread = e->th != NULL;
#else
    e->have_thread = pthread_create(&e->th, NULL, deep_thread, e) == 0;
#endif
  }
  return e;
}

RENG_API void reng_free(Reng *e) {
  if (!e) return;
  e->quit = 1;
  if (e->have_thread) {
#ifdef _WIN32
    WaitForSingleObject(e->th, 5000);
    CloseHandle(e->th);
#else
    pthread_join(e->th, NULL);
#endif
  }
  if (e->front) front_free(e->front);
  for (int i = 0; i < 2; i++) if (e->dec[i]) rtty_free(e->dec[i]);
  if (e->spec) spectrum_free(e->spec);
#ifdef IONOTTY_DEEP
  if (e->deep) deep_free(e->deep);
  free(e->win);
#endif
  lock_free(&e->lk);
  free(e);
}

RENG_API void reng_set_params(Reng *e, const RengParams *p) {
  lock(&e->lk);
  e->P = *p;
  rebuild_locked(e);
  unlock(&e->lk);
}

RENG_API void reng_set_tx(Reng *e, int tx) {
  lock(&e->lk);
  if (e->tx && !tx) for (int i = 0; i < 2; i++) if (e->dec[i]) rtty_resync(e->dec[i]);
  e->tx = tx;
  unlock(&e->lk);
}

RENG_API void reng_push(Reng *e, const float *x, int n) {
  float iq[CHUNK * 2 + 8];
  RttyChar text[256];
  lock(&e->lk);
  while (n > 0) {
    const int m = n > CHUNK ? CHUNK : n;
    if (e->front) {
      const int k = front_process(e->front, x, m, iq, CHUNK + 4);
      const float pk = front_take_peak(e->front);
      if (pk > e->peak) e->peak = pk;
      e->nin += m;
      const double t = (double)e->nin / RENG_FS;
      if (!e->tx) {
#ifdef IONOTTY_DEEP
        if (e->deep) deep_push(e->deep, x, m);
#endif
        for (int d = 0; d < 2; d++) {
          if (!e->dec[d]) continue;
          const int nc = rtty_process_ex(e->dec[d], iq, k, text, 256);
          put_chars(e, d, text, nc, t);
        }
        if (e->P.afc && e->dec[0]) {
          RttyStatus as;
          rtty_status(e->dec[0], &as);
#ifdef IONOTTY_DEEP
          if (e->deep) deep_set_offset(e->deep, as.centre_hz * (e->P.mark > e->P.space ? 1.0 : -1.0));
#endif
        }
#ifdef IONOTTY_DEEP
        if (e->dec[0]) {
          RttyStatus ps;
          rtty_status(e->dec[0], &ps);
          deep_follow_polarity(e, &ps);
        }
#endif
      }
#ifdef IONOTTY_DEEP
      else if (e->deep) {
        /* C keeps its own clock: silence while we transmit */
        static const float zero[CHUNK];
        deep_push(e->deep, zero, m);
      }
#endif
    }
    if (e->spec && spectrum_feed(e->spec, x, m)) {
      memcpy(e->bins, spectrum_bins(e->spec), sizeof e->bins);
      e->bins_new = 1;
    }
    x += m;
    n -= m;
  }
  unlock(&e->lk);
}

RENG_API int reng_take(Reng *e, int k, RengChar *out, int max) {
  if (k < 0 || k >= RENG_NDEC) return 0;
  int n = 0;
  lock(&e->lk);
  while (e->tail[k] != e->head[k] && n < max) {
    out[n++] = e->ring[k][e->tail[k]];
    e->tail[k] = (e->tail[k] + 1) % RING_N;
  }
  unlock(&e->lk);
  return n;
}

RENG_API void reng_status(Reng *e, RengStatus *s) {
  memset(s, 0, sizeof *s);
  lock(&e->lk);
  if (e->dec[0]) {
    RttyStatus st;
    rtty_status(e->dec[0], &st);
    s->acquired = st.acquired; s->sq_open = st.sq_open; s->reversed = st.reversed; s->fig = st.fig;
    s->centre_hz = st.centre_hz; s->snr_db = st.snr_db; s->quality = st.quality;
  }
  s->deep_state = e->deep_state;
#ifdef IONOTTY_DEEP
  if (e->deep) s->deep_lag = deep_mean_lag(e->deep);
#endif
  s->time = (double)e->nin / RENG_FS;
  s->peak = e->peak;
  e->peak = 0;
  unlock(&e->lk);
}

RENG_API int reng_spectrum(Reng *e, float *bins) {
  int got = 0;
  lock(&e->lk);
  if (e->bins_new) { memcpy(bins, e->bins, sizeof e->bins); e->bins_new = 0; got = 1; }
  unlock(&e->lk);
  return got;
}

RENG_API void reng_deep_run(Reng *e) {
  while (deep_step(e)) {}
}

RENG_API void reng_flush(Reng *e) {
#ifdef IONOTTY_DEEP
  static const float zero[CHUNK];
  if (!e->deep) return;
  /* a window's worth of silence pushes the last characters through C */
  for (int i = 0; i < (int)(12 * RENG_FS) / CHUNK; i++) {
    lock(&e->lk);
    if (e->deep) deep_push(e->deep, zero, CHUNK);
    unlock(&e->lk);
    if (!e->threaded) reng_deep_run(e);
  }
#else
  (void)e;
#endif
}

RENG_API const char *reng_version(void) {
#ifdef IONOTTY_DEEP
  return "rttyeng 0.1 (IonoTTY 1.0.0 core, A+B+C)";
#else
  return "rttyeng 0.1 (IonoTTY 1.0.0 core, A+B)";
#endif
}

/* ---- transmit -------------------------------------------------------------- */

struct RengTx {
  Lock    lk;
  RttyTx *tx;
  Afsk   *afsk;
};

RENG_API RengTx *reng_tx_new(double rate, double mark, double space, double baud,
                             double amp, double lead_s, double tail_s, int usos) {
  RengTx *t = calloc(1, sizeof *t);
  if (!t) return NULL;
  lock_init(&t->lk);
  AfskParams p;
  memset(&p, 0, sizeof p);
  p.rate = rate; p.mark = mark; p.space = space; p.baud = baud;
  p.stop_bits = 1.5; p.lead_s = lead_s; p.tail_s = tail_s;
  p.amp = amp < 0 ? 0 : amp > 1 ? 1 : amp;
  t->tx = rtx_new(usos);
  t->afsk = afsk_new(&p);
  if (!t->tx || !t->afsk) { reng_tx_free(t); return NULL; }
  return t;
}

RENG_API void reng_tx_free(RengTx *t) {
  if (!t) return;
  if (t->tx) rtx_free(t->tx);
  if (t->afsk) afsk_free(t->afsk);
  lock_free(&t->lk);
  free(t);
}

RENG_API int reng_tx_put(RengTx *t, const char *s) {
  int n = 0;
  lock(&t->lk);
  for (; s && *s; s++) n += rtx_put(t->tx, (unsigned char)*s);
  unlock(&t->lk);
  return n;
}

RENG_API void reng_tx_clear(RengTx *t) { lock(&t->lk); rtx_clear(t->tx); unlock(&t->lk); }
RENG_API int  reng_tx_count(RengTx *t) { lock(&t->lk); int n = rtx_count(t->tx); unlock(&t->lk); return n; }
RENG_API int  reng_tx_sendable(int c) { return rtx_sendable(c); }

RENG_API void reng_tx_start(RengTx *t) {
  lock(&t->lk);
  rtx_begin(t->tx);
  afsk_start(t->afsk);
  unlock(&t->lk);
}

RENG_API int reng_tx_render(RengTx *t, float *out, int n, int end, char *echo, int *necho, int echocap) {
  lock(&t->lk);
  int r = afsk_render(t->afsk, t->tx, end, out, n, echo, necho, echocap);
  unlock(&t->lk);
  return r;
}

RENG_API void reng_tx_abort(RengTx *t) { lock(&t->lk); rtx_clear(t->tx); afsk_abort(t->afsk); unlock(&t->lk); }
RENG_API int  reng_tx_active(RengTx *t) { lock(&t->lk); int a = afsk_active(t->afsk); unlock(&t->lk); return a; }
