/* front.h — audio front end: real audio → complex baseband for rtty_dec.
 * Mixes the mark/space pair's centre to 0 Hz (mark at +shift/2), low-pass
 * filters and decimates by an integer factor. GPL-3.0-or-later. */
#ifndef RTTY_FRONT_H
#define RTTY_FRONT_H
#ifdef __cplusplus
extern "C" {
#endif

typedef struct Front Front;

/* fs: audio rate; mark/space: audio tones (Hz); min_rate: the lowest
 * complex rate wanted (the decimation factor is floor(fs / min_rate)). */
Front *front_new(double fs, double mark, double space, double min_rate);
void   front_free(Front *f);
double front_out_rate(const Front *f);
/* Feed n real samples; writes up to maxout complex frames (I/Q interleaved)
 * to iq and returns how many. maxout ≥ n / decim + 1 is always enough. */
int    front_process(Front *f, const float *x, int n, float *iq, int maxout);
/* Peak of |x| since the last call (0..1 for float audio). */
float  front_take_peak(Front *f);

/* Complex rate a decoder needs for this shift with the given capture. */
double front_min_rate(double shift, double capture_hz);

#ifdef __cplusplus
}
#endif
#endif
