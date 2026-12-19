/* spectrum.h — MMTTY-style FFT for the shared memory's arrayFFT.
 * GPL-3.0-or-later. */
#ifndef RTTY_SPECTRUM_H
#define RTTY_SPECTRUM_H
#ifdef __cplusplus
extern "C" {
#endif
#define SPEC_N 2048            /* real FFT length; bin = fs / SPEC_N       */
typedef struct Spectrum Spectrum;
Spectrum *spectrum_new(double fs);
void      spectrum_free(Spectrum *s);
/* Feed audio; returns 1 when a new frame of SPEC_N/2 bins is ready. */
int       spectrum_feed(Spectrum *s, const float *x, int n);
/* Smoothed magnitude in dB-like units (roughly 0..256, MMTTY's scale),
 * SPEC_N/2 values, bin i at i·fs/SPEC_N Hz. */
const float *spectrum_bins(const Spectrum *s);
double    spectrum_fs(const Spectrum *s);
#ifdef __cplusplus
}
#endif
#endif
