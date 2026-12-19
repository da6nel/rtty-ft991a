// RTTY · FT-991A Edition · DA6NEL — Zugriff auf die native Engine (native/rttyeng.c)
// Die Decoder A, B und C stammen aus IonoTTY (OK2ZAW), IonoSpotter (OK1HRA) und DeepRTTY (e04).
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Rtty.Decoding;

namespace Rtty.Native
{
    /// <summary>Einstellungen der Decoder (wie im Original-IonoTTY).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct EngineParams
    {
        public double Mark, Space, Baud;
        public int Afc, Rev, Uos;
        public int DeepOn, DeepLowCpu;

        public static EngineParams Default => new() { Mark = 2125, Space = 2295, Baud = 45.45, Afc = 1, Uos = 1, DeepOn = 1 };
    }

    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct RengChar
    {
        public byte C, Code, Fig, Conf;
        public fixed float Llr[5];
        public double T;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct EngineStatus
    {
        public int Acquired, SqOpen, Reversed, Fig;
        public double CentreHz, SnrDb, Quality;
        /// <summary>Decoder C: 0 aus, 1 läuft, 2 nur bei 45,45 Bd/170 Hz, 3 Netz fehlt.</summary>
        public int DeepState;
        public double DeepLag;
        public double Time;
        public float Peak;
    }

    internal static class Reng
    {
        private const string Lib = "rttyeng";
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr reng_new(int threaded);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void reng_free(IntPtr e);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void reng_set_params(IntPtr e, ref EngineParams p);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern unsafe void reng_push(IntPtr e, float* x, int n);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void reng_set_tx(IntPtr e, int tx);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern unsafe int reng_take(IntPtr e, int dec, RengChar* o, int max);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void reng_status(IntPtr e, out EngineStatus s);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern unsafe int reng_spectrum(IntPtr e, float* bins);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void reng_deep_run(IntPtr e);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void reng_flush(IntPtr e);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr reng_version();

        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern IntPtr reng_tx_new(double rate, double mark, double space, double baud, double amp, double lead, double tail, int usos);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void reng_tx_free(IntPtr t);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int reng_tx_put(IntPtr t, [MarshalAs(UnmanagedType.LPStr)] string text);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void reng_tx_clear(IntPtr t);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int reng_tx_count(IntPtr t);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int reng_tx_sendable(int c);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void reng_tx_start(IntPtr t);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern unsafe int reng_tx_render(IntPtr t, float* o, int n, int end, byte* echo, int* necho, int cap);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern void reng_tx_abort(IntPtr t);
        [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)] public static extern int reng_tx_active(IntPtr t);
    }

    /// <summary>
    /// Die Empfangskette: Audio (mono, <see cref="SampleRate"/>) hinein, Zeichen der drei Decoder mit Zeitstempel heraus.
    /// </summary>
    public sealed class RttyEngine : IDisposable
    {
        public const int SampleRate = 11025;
        public const int SpectrumBins = 1024;
        private IntPtr _h;
        private readonly RengChar[] _buf = new RengChar[1024];

        /// <param name="threaded">true: Decoder C rechnet auf einem eigenen Thread (Programm); false: <see cref="RunDeep"/> (Testbank).</param>
        public RttyEngine(bool threaded = true)
        {
            _h = Reng.reng_new(threaded ? 1 : 0);
            if (_h == IntPtr.Zero) throw new InvalidOperationException("rttyeng: kein Speicher");
            Params = EngineParams.Default;
        }

        public static string Version => Marshal.PtrToStringAnsi(Reng.reng_version()) ?? "";

        public EngineParams Params { get; private set; }

        public void SetParams(EngineParams p)
        {
            Params = p;
            Reng.reng_set_params(_h, ref p);
        }

        public unsafe void Push(float[] x, int n)
        {
            if (n <= 0) return;
            fixed (float* p = x) Reng.reng_push(_h, p, Math.Min(n, x.Length));
        }

        public void SetTx(bool tx) => Reng.reng_set_tx(_h, tx ? 1 : 0);

        /// <summary>Neue Zeichen eines Decoders (0 = A, 1 = B, 2 = C).</summary>
        public unsafe List<DecodedChar> Take(DecoderId dec)
        {
            var list = new List<DecodedChar>();
            while (true)
            {
                int n;
                fixed (RengChar* p = _buf) n = Reng.reng_take(_h, (int)dec, p, _buf.Length);
                for (int i = 0; i < n; i++)
                {
                    var r = _buf[i];
                    var llr = new float[5];
                    for (int k = 0; k < 5; k++) llr[k] = r.Llr[k];
                    list.Add(new DecodedChar((char)r.C, r.Code, r.Fig != 0, r.Conf, llr, r.T, dec));
                }
                if (n < _buf.Length) break;
            }
            return list;
        }

        public EngineStatus Status()
        {
            Reng.reng_status(_h, out var s);
            return s;
        }

        /// <summary>Neues Spektrum (0…5512 Hz, MMTTY-Skala ~0…256)? true = in <paramref name="bins"/> kopiert.</summary>
        public unsafe bool Spectrum(float[] bins)
        {
            if (bins.Length < SpectrumBins) throw new ArgumentException("bins");
            fixed (float* p = bins) return Reng.reng_spectrum(_h, p) != 0;
        }

        public void RunDeep() => Reng.reng_deep_run(_h);
        public void Flush() => Reng.reng_flush(_h);

        public void Dispose()
        {
            var h = _h;
            _h = IntPtr.Zero;
            if (h != IntPtr.Zero) Reng.reng_free(h);
        }
    }
}
