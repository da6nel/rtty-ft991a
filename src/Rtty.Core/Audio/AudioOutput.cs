// RTTY · FT-991A Edition · DA6NEL — Tonausgabe für AFSK (PortAudio, Aufbau wie CWKey FT-991A Edition AudioOutput)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Runtime.InteropServices;
using PortAudioSharp;

namespace Rtty.Audio
{
    /// <summary>
    /// Wiedergabe auf eine Soundkarte, z. B. „Lautsprecher (USB Audio CODEC)“ des FT-991A. Die Abtastwerte holt sich der
    /// Strom selbst über <see cref="Render"/> (im Audio-Thread), so läuft der RTTY-Leerlauf ohne Lücken, und getippter
    /// Text geht sofort hinaus.
    /// </summary>
    public sealed class AudioOutput : IDisposable
    {
        private PortAudioSharp.Stream? _stream;
        private readonly int _channels;
        private float[] _mono = new float[4096];
        private float[] _tmp = new float[8192];

        /// <summary>Füllt (Puffer, Anzahl) mono −1…1; ohne Ziel: Stille.</summary>
        public Action<float[], int>? Render { get; set; }

        public string DeviceName { get; }
        public int SampleRate { get; }

        public AudioOutput(string nameContains, int sampleRate = 48000)
        {
            AudioInput.Init();
            try
            {
                int dev = -1;
                string want = (nameContains ?? "").Trim();
                int n = PortAudio.DeviceCount;
                if (want.Length > 0)
                {
                    for (int i = 0; i < n && dev < 0; i++)
                    {
                        var d = PortAudio.GetDeviceInfo(i);
                        if (d.maxOutputChannels > 0 && string.Equals(d.name, want, StringComparison.OrdinalIgnoreCase)) dev = i;
                    }
                    for (int i = 0; i < n && dev < 0; i++)
                    {
                        var d = PortAudio.GetDeviceInfo(i);
                        if (d.maxOutputChannels > 0 && d.name.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0) dev = i;
                    }
                    if (dev < 0) throw new InvalidOperationException($"Audio: kein Ausgang „{want}“");
                }
                else dev = PortAudio.DefaultOutputDevice;
                if (dev < 0) throw new InvalidOperationException("Audio: kein Ausgabegerät");
                var info = PortAudio.GetDeviceInfo(dev);
                DeviceName = info.name;
                SampleRate = sampleRate;
                _channels = Math.Clamp(info.maxOutputChannels, 1, 2);
                var p = new StreamParameters
                {
                    device = dev,
                    channelCount = _channels,
                    sampleFormat = SampleFormat.Float32,
                    suggestedLatency = info.defaultLowOutputLatency,
                    hostApiSpecificStreamInfo = IntPtr.Zero,
                };
                _stream = new PortAudioSharp.Stream(null, p, sampleRate, 512, StreamFlags.ClipOff, OnAudio, IntPtr.Zero);
                _stream.Start();
            }
            catch
            {
                try { _stream?.Dispose(); } catch { }
                _stream = null;
                AudioInput.Term();
                throw;
            }
        }

        private StreamCallbackResult OnAudio(IntPtr input, IntPtr output, uint frameCount, ref StreamCallbackTimeInfo timeInfo, StreamCallbackFlags statusFlags, IntPtr userData)
        {
            int frames = (int)frameCount;
            if (_mono.Length < frames) _mono = new float[frames];
            int total = frames * _channels;
            if (_tmp.Length < total) _tmp = new float[total];
            Array.Clear(_mono, 0, frames);
            try { Render?.Invoke(_mono, frames); } catch { }
            for (int i = 0; i < frames; i++)
                for (int c = 0; c < _channels; c++) _tmp[i * _channels + c] = _mono[i];
            Marshal.Copy(_tmp, 0, output, total);
            return StreamCallbackResult.Continue;
        }

        public void Dispose()
        {
            var s = _stream;
            _stream = null;
            if (s == null) return;
            try { s.Stop(); } catch { }
            try { s.Dispose(); } catch { }
            AudioInput.Term();
        }
    }
}
