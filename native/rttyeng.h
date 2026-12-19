/* rttyeng.h — RTTY · FT-991A Edition · DA6NEL: the receive engine as a DLL.
 *
 * The decoders are IonoTTY's (OK2ZAW, ok2zaw/IonoTTY, GPL-3.0-or-later),
 * which come from IonoSpotter (OK1HRA) and, for decoder C, e04's DeepRTTY:
 *   A  ML slicer, sync, per-tone likelihood          (rtty_dec.c)
 *   B  ATC slicer, Bayes timing                      (rtty_dec.c)
 *   C  DeepRTTY neural network, 45.45 Bd / 170 Hz    (deep.c, drtty)
 * The set-up of A, B and C follows IonoTTY's mac/engine.c. New here: every
 * character carries the time (seconds of audio) at which it was read, so the
 * application can line the three decoders up and vote per character.
 *
 * The application pushes mono audio at RENG_FS; decoder C runs on a worker
 * thread (or synchronously with reng_deep_run for offline tests).
 *
 * GPL-3.0-or-later. */
#ifndef RTTYENG_H
#define RTTYENG_H
#include "ionotty/core/rtty_dec.h"
#ifdef __cplusplus
extern "C" {
#endif

#ifdef _WIN32
#define RENG_API __declspec(dllexport)
#else
#define RENG_API __attribute__((visibility("default")))
#endif

#define RENG_FS   11025.0
#define RENG_NDEC 3
#define RENG_SPEC_BINS 1024

typedef struct {
  double mark, space, baud;   /* audio Hz; mark above space = LSB as usual */
  int    afc, rev, uos;
  int    deep_on;             /* decoder C */
  int    deep_lowcpu;         /* C: longer hop, less CPU                   */
} RengParams;

typedef struct {
  char          c;            /* printable ASCII, '\r' or '\n'             */
  unsigned char code;         /* 5-bit ITA2                                 */
  unsigned char fig;          /* read in figures shift                      */
  unsigned char conf;         /* 0..255                                     */
  float         llr[5];       /* A, B: soft bits (> 0 = mark); C: 0          */
  double        t;            /* seconds of audio since reng_new            */
} RengChar;

typedef struct {
  int    acquired, sq_open, reversed, fig;
  double centre_hz, snr_db, quality;
  int    deep_state;          /* 0 off, 1 running, 2 not 45.45/170, 3 no net */
  double deep_lag;            /* C: mean seconds behind the audio            */
  double time;                /* seconds of audio pushed                    */
  float  peak;                /* input peak since the last status, 0..1     */
} RengStatus;

typedef struct Reng Reng;

RENG_API Reng *reng_new(int threaded);
RENG_API void  reng_free(Reng *e);
RENG_API void  reng_default_params(RengParams *p);
RENG_API void  reng_set_params(Reng *e, const RengParams *p);
/* n mono samples at RENG_FS */
RENG_API void  reng_push(Reng *e, const float *x, int n);
/* pause decoding (while transmitting) */
RENG_API void  reng_set_tx(Reng *e, int tx);
/* the characters decoder dec (0 A, 1 B, 2 C) read since the last call */
RENG_API int   reng_take(Reng *e, int dec, RengChar *out, int max);
RENG_API void  reng_status(Reng *e, RengStatus *s);
/* new spectrum frame (RENG_SPEC_BINS bins, 0..5512 Hz)? 1 = copied */
RENG_API int   reng_spectrum(Reng *e, float *bins);
/* offline: run decoder C over every window that is due (threaded = 0) */
RENG_API void  reng_deep_run(Reng *e);
/* offline, at the end: let C read the last window too */
RENG_API void  reng_flush(Reng *e);
RENG_API const char *reng_version(void);

/* ---- transmit: IonoTTY's ITA2 encoder and AFSK modulator (core/tx.c),
 * shift rules as TinyFSK (K0SM). Thread-safe: text from the GUI thread,
 * samples from the audio thread. ------------------------------------------ */
typedef struct RengTx RengTx;
/* usos: 0 off, 1 on, 2 MMTTY-compatible */
RENG_API RengTx *reng_tx_new(double rate, double mark, double space, double baud,
                             double amp, double lead_s, double tail_s, int usos);
RENG_API void    reng_tx_free(RengTx *t);
/* queue text; returns the characters queued (others are not ITA2) */
RENG_API int     reng_tx_put(RengTx *t, const char *text);
RENG_API void    reng_tx_clear(RengTx *t);
RENG_API int     reng_tx_count(RengTx *t);
RENG_API int     reng_tx_sendable(int c);
/* start keying (lead of mark first) */
RENG_API void    reng_tx_start(RengTx *t);
/* end = stop when the text runs out (else diddle); the characters whose stop
 * bit went out go to echo. 1 while on the air, 0 once silent. */
RENG_API int     reng_tx_render(RengTx *t, float *out, int n, int end,
                                char *echo, int *necho, int echocap);
RENG_API void    reng_tx_abort(RengTx *t);
RENG_API int     reng_tx_active(RengTx *t);

#ifdef __cplusplus
}
#endif
#endif
