// RTTY · FT-991A Edition · DA6NEL — WAV-Mitschnitt (mono, 16 bit), Kopf wird beim Schließen ergänzt
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;

namespace Rtty.Dsp
{
    public sealed class WavRecorder : IDisposable
    {
        private readonly FileStream _fs;
        private readonly BinaryWriter _w;
        private readonly int _rate;
        private long _samples;
        public string Path { get; }

        public WavRecorder(string path, int rate)
        {
            Path = path;
            _rate = rate;
            _fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
            _w = new BinaryWriter(_fs);
            WriteHeader();
        }

        private void WriteHeader()
        {
            long data = _samples * 2;
            _w.Seek(0, SeekOrigin.Begin);
            _w.Write("RIFF"u8.ToArray());
            _w.Write((int)Math.Min(int.MaxValue, 36 + data));
            _w.Write("WAVEfmt "u8.ToArray());
            _w.Write(16); _w.Write((short)1); _w.Write((short)1);
            _w.Write(_rate); _w.Write(_rate * 2); _w.Write((short)2); _w.Write((short)16);
            _w.Write("data"u8.ToArray());
            _w.Write((int)Math.Min(int.MaxValue, data));
            _w.Seek(0, SeekOrigin.End);
        }

        public void Write(float[] x, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float v = Math.Clamp(x[i], -1f, 1f);
                _w.Write((short)Math.Round(v * 32767f));
            }
            _samples += n;
        }

        public void Dispose()
        {
            try { WriteHeader(); _w.Flush(); } catch { }
            _w.Dispose();
        }
    }
}
