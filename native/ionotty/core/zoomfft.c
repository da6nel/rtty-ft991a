/* zoomfft.c — see zoomfft.h. GPL-3.0-or-later. */
#include "zoomfft.h"

#include <math.h>
#include <stdlib.h>
#include <string.h>

#ifndef M_PI
#define M_PI 3.14159265358979323846
#endif

#define ZMAXN   4096
#define ZMAXTAP 511

struct ZoomFft {
  double fs, fc, fsd;
  int    dec, n, hop, ntap;
  double ph, dph;                 /* mixer phase                        */
  float  tap[ZMAXTAP];
  float  zr[ZMAXTAP], zi[ZMAXTAP];/* mixed input history (circular)     */
  int    zpos, dcount;
  float  br[ZMAXN], bi[ZMAXN];    /* decimated samples                  */
  int    fill, since;
  float  win[ZMAXN];
  float  re[ZMAXN], im[ZMAXN];
  float  out[ZMAXN];
  int    primed;
};

static void cfft(float *re, float *im, int n) {
  for (int i = 1, j = 0; i < n; i++) {
    int bit = n >> 1;
    for (; j & bit; bit >>= 1) j ^= bit;
    j ^= bit;
    if (i < j) {
      float t = re[i]; re[i] = re[j]; re[j] = t;
      t = im[i]; im[i] = im[j]; im[j] = t;
    }
  }
  for (int len = 2; len <= n; len <<= 1) {
    const double ang = -2.0 * M_PI / len;
    for (int k = 0; k < len / 2; k++) {
      const float wr = (float)cos(ang * k), wi = (float)sin(ang * k);
      for (int i = 0; i < n; i += len) {
        const int a = i + k, b = a + len / 2;
        const float xr = re[b] * wr - im[b] * wi;
        const float xi = re[b] * wi + im[b] * wr;
        re[b] = re[a] - xr; im[b] = im[a] - xi;
        re[a] += xr;        im[a] += xi;
      }
    }
  }
}

ZoomFft *zoom_new(double fs, double fc, double span) {
  if (span < 50) span = 50;
  ZoomFft *z = calloc(1, sizeof *z);
  if (!z) return NULL;
  z->fs = fs;
  z->fc = fc;
  z->dec = (int)(fs / (span * 1.3));
  if (z->dec < 1) z->dec = 1;
  z->fsd = fs / z->dec;
  /* bins: ~450 across the span, but no finer than 1.5 Hz (the window
   * would grow past ~0.7 s and smear the keying too much) */
  double df = span / 450.0;
  if (df < 1.5) df = 1.5;
  int n = 256;
  while (n < ZMAXN && z->fsd / (2 * n) >= df) n <<= 1;
  while (n > 256 && n / z->fsd > 0.7) n >>= 1;
  z->n = n;
  z->hop = n / 4;
  if (z->hop > (int)(z->fsd * 0.1)) z->hop = (int)(z->fsd * 0.1);
  if (z->hop < 1) z->hop = 1;
  /* low-pass: Hamming windowed sinc, cut a bit past the span's edge */
  int nt = 8 * z->dec + 1;
  if (nt > ZMAXTAP) nt = ZMAXTAP;
  if (nt < 1) nt = 1;
  z->ntap = nt;
  const double fcut = 0.5 * span * 1.15 / fs;
  double sum = 0;
  for (int i = 0; i < nt; i++) {
    const double m = i - (nt - 1) / 2.0;
    const double s = m == 0 ? 2.0 * fcut : sin(2.0 * M_PI * fcut * m) / (M_PI * m);
    const double w = nt > 1 ? 0.54 - 0.46 * cos(2.0 * M_PI * i / (nt - 1)) : 1.0;
    z->tap[i] = (float)(s * w);
    sum += s * w;
  }
  for (int i = 0; i < nt; i++) z->tap[i] = (float)(z->tap[i] / sum);
  z->dph = 2.0 * M_PI * fc / fs;
  for (int i = 0; i < n; i++) z->win[i] = (float)(0.5 - 0.5 * cos(2.0 * M_PI * i / (n - 1)));
  return z;
}

void zoom_free(ZoomFft *z) { free(z); }

int zoom_feed(ZoomFft *z, const float *x, int cnt) {
  int ready = 0;
  for (int i = 0; i < cnt; i++) {
    z->zr[z->zpos] = (float)(x[i] * cos(z->ph));
    z->zi[z->zpos] = (float)(-x[i] * sin(z->ph));
    z->ph += z->dph;
    if (z->ph > 2.0 * M_PI) z->ph -= 2.0 * M_PI;
    z->zpos = (z->zpos + 1) % z->ntap;
    if (++z->dcount < z->dec) continue;
    z->dcount = 0;
    float ar = 0, ai = 0;
    int p = z->zpos;
    for (int k = 0; k < z->ntap; k++) {
      ar += z->tap[k] * z->zr[p];
      ai += z->tap[k] * z->zi[p];
      if (++p == z->ntap) p = 0;
    }
    /* sliding frame */
    if (z->fill < z->n) { z->br[z->fill] = ar; z->bi[z->fill] = ai; z->fill++; }
    else {
      memmove(z->br, z->br + 1, sizeof(float) * (z->n - 1));
      memmove(z->bi, z->bi + 1, sizeof(float) * (z->n - 1));
      z->br[z->n - 1] = ar; z->bi[z->n - 1] = ai;
    }
    if (z->fill < z->n || ++z->since < z->hop) continue;
    z->since = 0;
    const int n = z->n;
    for (int k = 0; k < n; k++) { z->re[k] = z->br[k] * z->win[k]; z->im[k] = z->bi[k] * z->win[k]; }
    cfft(z->re, z->im, n);
    for (int k = 0; k < n; k++) {
      const int src = (k + n / 2) % n;          /* fftshift: f0 = fc - fsd/2 */
      const double p = (double)z->re[src] * z->re[src] + (double)z->im[src] * z->im[src];
      /* the mixer halves the tone like a real FFT's one-sided bin, so
       * spectrum.c's scaling gives the same level */
      const double v = 2.5 * (10.0 * log10(p / (0.25 * n * n) + 1e-12) + 100.0);
      z->out[k] = z->primed ? (float)(z->out[k] + 0.5 * (v - z->out[k])) : (float)v;
    }
    z->primed = 1;
    ready = 1;
  }
  return ready;
}

const float *zoom_bins(const ZoomFft *z, int *n, double *f0, double *df) {
  if (n) *n = z->n;
  if (df) *df = z->fsd / z->n;
  if (f0) *f0 = z->fc - z->fsd / 2.0;
  return z->out;
}
