/* zoomfft.h — a fine spectrum of a narrow band (0.5.5): the audio is
 * mixed down to the band's centre, low-pass filtered, decimated and run
 * through a complex FFT, so a 250..1000 Hz span gets ~1.5..2.5 Hz bins
 * instead of the full-band FFT's 5.4 Hz. GPL-3.0-or-later. */
#ifndef RTTY_ZOOMFFT_H
#define RTTY_ZOOMFFT_H
#ifdef __cplusplus
extern "C" {
#endif
typedef struct ZoomFft ZoomFft;
/* fs: input rate; fc: centre of the band; span: its width (Hz). */
ZoomFft *zoom_new(double fs, double fc, double span);
void     zoom_free(ZoomFft *z);
/* Feed real audio; returns 1 when a new frame is ready. */
int      zoom_feed(ZoomFft *z, const float *x, int n);
/* The frame: n bins from f0 upwards, df apart, in spectrum.c's units
 * (2.5 per dB, same level scale), time-smoothed. */
const float *zoom_bins(const ZoomFft *z, int *n, double *f0, double *df);
#ifdef __cplusplus
}
#endif
#endif
