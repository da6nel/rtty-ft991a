/* spectrum.c — see spectrum.h. GPL-3.0-or-later. */
#include "spectrum.h"

#include <math.h>
#include <stdlib.h>
#include <string.h>

#ifndef M_PI
#define M_PI 3.14159265358979323846
#endif

struct Spectrum {
  double fs;
  float  buf[SPEC_N];
  int    fill;
  float  win[SPEC_N];
  float  re[SPEC_N], im[SPEC_N];
  float  out[SPEC_N / 2];
  int    primed;
};

static void fft(float *re, float *im, int n) {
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

Spectrum *spectrum_new(double fs) {
  Spectrum *s = calloc(1, sizeof *s);
  if (!s) return NULL;
  s->fs = fs;
  for (int i = 0; i < SPEC_N; i++)
    s->win[i] = (float)(0.5 - 0.5 * cos(2.0 * M_PI * i / (SPEC_N - 1)));
  return s;
}

void spectrum_free(Spectrum *s) { free(s); }
double spectrum_fs(const Spectrum *s) { return s->fs; }
const float *spectrum_bins(const Spectrum *s) { return s->out; }

int spectrum_feed(Spectrum *s, const float *x, int n) {
  int ready = 0;
  for (int i = 0; i < n; i++) {
    s->buf[s->fill++] = x[i];
    if (s->fill < SPEC_N) continue;
    for (int k = 0; k < SPEC_N; k++) { s->re[k] = s->buf[k] * s->win[k]; s->im[k] = 0.0f; }
    fft(s->re, s->im, SPEC_N);
    for (int k = 0; k < SPEC_N / 2; k++) {
      const double p = (double)s->re[k] * s->re[k] + (double)s->im[k] * s->im[k];
      /* full-scale sine ≈ 0 dB → ~250; −100 dB → 0 */
      double v = 2.5 * (10.0 * log10(p / (0.25 * SPEC_N * SPEC_N) + 1e-12) + 100.0);
      if (v < 0) v = 0;
      s->out[k] = s->primed ? (float)(s->out[k] + 0.5 * (v - s->out[k])) : (float)v;
    }
    s->primed = 1;
    /* 50 % overlap */
    memmove(s->buf, s->buf + SPEC_N / 2, sizeof(float) * (SPEC_N / 2));
    s->fill = SPEC_N / 2;
    ready = 1;
  }
  return ready;
}
