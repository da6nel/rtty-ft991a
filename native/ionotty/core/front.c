/* front.c — see front.h. GPL-3.0-or-later. */
#include "front.h"

#include <math.h>
#include <stdlib.h>
#include <string.h>

#ifndef M_PI
#define M_PI 3.14159265358979323846
#endif

struct Front {
  double fs, out_rate;
  int    decim, ntaps, phase_cnt;
  float *taps;
  float *ring;          /* 2 × ntaps complex, written twice for contiguity */
  int    rpos;
  double ph, dph;
  int    flip;          /* mark below space: conjugate                      */
  float  peak;
};

double front_min_rate(double shift, double capture_hz) {
  double r = 2.0 * (fabs(shift) / 2.0 + capture_hz + 60.0);
  return r < 500.0 ? 500.0 : r;
}

Front *front_new(double fs, double mark, double space, double min_rate) {
  Front *f = calloc(1, sizeof *f);
  if (!f) return NULL;
  f->fs = fs;
  f->decim = (int)floor(fs / (min_rate > 1 ? min_rate : 500.0));
  if (f->decim < 1) f->decim = 1;
  f->out_rate = fs / f->decim;
  f->ntaps = 48 * f->decim + 1;
  f->taps = malloc(sizeof(float) * f->ntaps);
  f->ring = calloc((size_t)f->ntaps * 4, sizeof(float));
  if (!f->taps || !f->ring) { front_free(f); return NULL; }
  /* Blackman windowed sinc, cutoff 0.42 × out rate, unity DC gain. */
  const double fc = 0.42 * f->out_rate / fs;
  const int m = f->ntaps - 1;
  double sum = 0.0;
  for (int i = 0; i <= m; i++) {
    const double k = i - m / 2.0;
    const double s = fabs(k) < 1e-9 ? 2.0 * fc : sin(2.0 * M_PI * fc * k) / (M_PI * k);
    const double w = 0.42 - 0.5 * cos(2.0 * M_PI * i / m) + 0.08 * cos(4.0 * M_PI * i / m);
    f->taps[i] = (float)(s * w);
    sum += s * w;
  }
  for (int i = 0; i <= m; i++) f->taps[i] = (float)(f->taps[i] / sum);
  f->dph = 2.0 * M_PI * 0.5 * (mark + space) / fs;
  f->flip = mark < space;
  return f;
}

void front_free(Front *f) {
  if (!f) return;
  free(f->taps);
  free(f->ring);
  free(f);
}

double front_out_rate(const Front *f) { return f->out_rate; }

float front_take_peak(Front *f) {
  const float p = f->peak;
  f->peak = 0.0f;
  return p;
}

int front_process(Front *f, const float *x, int n, float *iq, int maxout) {
  int out = 0;
  const int N = f->ntaps;
  for (int i = 0; i < n; i++) {
    const float a = fabsf(x[i]);
    if (a > f->peak) f->peak = a;
    /* x · e^{−jφ}: the centre lands on 0 Hz, the higher tone positive. */
    const float re = (float)(x[i] * cos(f->ph));
    float im = (float)(-x[i] * sin(f->ph));
    if (f->flip) im = -im;
    f->ph += f->dph;
    if (f->ph > 2.0 * M_PI) f->ph -= 2.0 * M_PI;
    f->ring[2 * f->rpos] = re;
    f->ring[2 * f->rpos + 1] = im;
    f->ring[2 * (f->rpos + N)] = re;
    f->ring[2 * (f->rpos + N) + 1] = im;
    f->rpos = (f->rpos + 1) % N;
    if (++f->phase_cnt >= f->decim) {
      f->phase_cnt = 0;
      if (out >= maxout) continue;
      /* ring[rpos .. rpos+N) is oldest → newest */
      const float *r = f->ring + 2 * f->rpos;
      double sr = 0.0, si = 0.0;
      for (int k = 0; k < N; k++) {
        sr += r[2 * k] * f->taps[k];
        si += r[2 * k + 1] * f->taps[k];
      }
      iq[2 * out] = (float)(2.0 * sr);   /* ×2: one side of a real tone */
      iq[2 * out + 1] = (float)(2.0 * si);
      out++;
    }
  }
  return out;
}
