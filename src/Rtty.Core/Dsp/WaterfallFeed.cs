// RTTY · FT-991A Edition · DA6NEL — feiner Wasserfall: kurze FFTs, damit die einzelnen Bits sichtbar werden
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace Rtty.Dsp
{
    /// <summary>
    /// Zeilen für den Wasserfall aus dem 11.025-Hz-Audio: FFT über 2048 Werte (5,4 Hz je Bin, Hann-Fenster), alle 512
    /// Werte eine Zeile (46 ms). Werte in dB. Die Bits zeigt die Leiste unter dem Wasserfall, nicht die FFT.
    /// </summary>
    public sealed class WaterfallFeed
    {
        public const int N = 2048, Hop = 512;
        private readonly int _rate;
        private readonly float[] _buf = new float[N];
        private readonly float[] _win = new float[N];
        private readonly double[] _re = new double[N], _im = new double[N];
        private int _fill;
        private long _samples;
        private readonly Queue<(double t, float[] db)> _cols = new();
        private readonly object _lock = new();

        public double BinHz => (double)_rate / N;
        public int Bins => N / 2;

        public WaterfallFeed(int rate)
        {
            _rate = rate;
            for (int i = 0; i < N; i++) _win[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (N - 1)));
        }

        public void Push(float[] x, int n)
        {
            lock (_lock)
            {
                for (int i = 0; i < n; i++)
                {
                    _buf[_fill++] = x[i];
                    _samples++;
                    if (_fill < N) continue;
                    for (int k = 0; k < N; k++) { _re[k] = _buf[k] * _win[k]; _im[k] = 0; }
                    Fft(_re, _im);
                    var db = new float[N / 2];
                    for (int k = 0; k < N / 2; k++)
                        db[k] = (float)(10 * Math.Log10(_re[k] * _re[k] + _im[k] * _im[k] + 1e-12));
                    // Zeit der Fenstermitte
                    double t = (_samples - N / 2) / (double)_rate;
                    _cols.Enqueue((t, db));
                    while (_cols.Count > 400) _cols.Dequeue();
                    Array.Copy(_buf, Hop, _buf, 0, N - Hop);
                    _fill = N - Hop;
                }
            }
        }

        public List<(double t, float[] db)> Take()
        {
            lock (_lock)
            {
                var l = new List<(double, float[])>(_cols);
                _cols.Clear();
                return l;
            }
        }

        /// <summary>Radix-2-FFT an Ort und Stelle.</summary>
        public static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len;
                double wr = Math.Cos(ang), wi = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = a + len / 2;
                        double tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - tr; im[b] = im[a] - ti;
                        re[a] += tr; im[a] += ti;
                        double ncr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr; cr = ncr;
                    }
                }
            }
        }
    }
}
