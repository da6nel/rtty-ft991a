// RTTY · FT-991A Edition · DA6NEL — AFSK-Sender (ITA2 und Modulator aus IonoTTY, core/tx.c)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Text;

namespace Rtty.Native
{
    /// <summary>
    /// Erzeugt das RTTY-Tonsignal für die Soundkarte (DATA-LSB am FT-991A): Text → Baudot mit Umschaltzeichen nach
    /// TinyFSK-Regeln, 1,5 Stoppbits, weiche Flanken. Zwischen den Zeichen läuft Leerlauf (Diddle), bis
    /// <see cref="Render"/> mit end = true aufgerufen wird und der Text aufgebraucht ist.
    /// </summary>
    public sealed class AfskTransmitter : IDisposable
    {
        private IntPtr _h;
        private readonly byte[] _echo = new byte[256];

        public int SampleRate { get; }
        public double Mark { get; }
        public double Space { get; }

        /// <param name="usos">0 aus, 1 an, 2 wie MMTTY.</param>
        public AfskTransmitter(int sampleRate, double mark, double space, double baud, double amplitude,
            double leadSeconds = 0.15, double tailSeconds = 0.05, int usos = 1)
        {
            SampleRate = sampleRate; Mark = mark; Space = space;
            _h = Reng.reng_tx_new(sampleRate, mark, space, baud, amplitude, leadSeconds, tailSeconds, usos);
            if (_h == IntPtr.Zero) throw new InvalidOperationException("AFSK: kein Speicher");
        }

        public static bool Sendable(char c) => c < 128 && Reng.reng_tx_sendable(c) != 0;

        /// <summary>Text anhängen; Rückgabe: angenommene Zeichen.</summary>
        public int Put(string text) => string.IsNullOrEmpty(text) ? 0 : Reng.reng_tx_put(_h, text.ToUpperInvariant());
        public void Clear() => Reng.reng_tx_clear(_h);
        public int Pending => Reng.reng_tx_count(_h);
        public void Start() => Reng.reng_tx_start(_h);
        public void Abort() => Reng.reng_tx_abort(_h);
        public bool Active => Reng.reng_tx_active(_h) != 0;

        /// <summary>
        /// <paramref name="n"/> Abtastwerte erzeugen. Gesendete Zeichen (Stoppbit raus) kommen in <paramref name="echo"/>.
        /// Rückgabe: true, solange gesendet wird.
        /// </summary>
        public unsafe bool Render(float[] output, int n, bool end, StringBuilder? echo)
        {
            int ne = 0, r;
            fixed (float* o = output)
            fixed (byte* e = _echo)
                r = Reng.reng_tx_render(_h, o, Math.Min(n, output.Length), end ? 1 : 0, e, &ne, _echo.Length);
            if (echo != null) for (int i = 0; i < ne; i++) echo.Append((char)_echo[i]);
            return r != 0;
        }

        public void Dispose()
        {
            var h = _h;
            _h = IntPtr.Zero;
            if (h != IntPtr.Zero) Reng.reng_tx_free(h);
        }
    }
}
