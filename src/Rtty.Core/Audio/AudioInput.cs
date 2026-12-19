// Aus CWKey FT-991A Edition 0.9.9 übernommen (HF-Sun-SDR)
// Copyright (C) 2026 IZ0JNY
// Anpassung für Yaesu FT-991A (USB-Audio), 2026
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using PortAudioSharp;
using Rtty;

namespace Rtty.Audio
{
    /// <summary>
    /// Audioaufnahme von einer Soundkarte mit PortAudio (Windows, Linux, macOS), z. B. vom «USB Audio CODEC»
    /// des FT-991A. Liefert Mono-Blöcke als float −1…1.
    /// </summary>
    public sealed class AudioInput : IDisposable
    {
        private static readonly object InitLock = new();
        private static int _initCount;

        private PortAudioSharp.Stream? _stream;
        private float[] _buf = new float[4096];
        private readonly int _channels;

        /// <summary>Audio: Abtastwerte (mono), Anzahl, Abtastrate.</summary>
        public event Action<float[], int, int>? Samples;

        public string DeviceName { get; }
        public int SampleRate { get; }

        internal static void Init()
        {
            lock (InitLock)
            {
                if (_initCount++ == 0) PortAudio.Initialize();
            }
        }

        internal static void Term()
        {
            lock (InitLock)
            {
                if (_initCount > 0 && --_initCount == 0) { try { PortAudio.Terminate(); } catch { } }
            }
        }

        /// <summary>Namen aller Wiedergabegeräte (für die Auswahl in den Einstellungen).</summary>
        public static List<string> OutputDevices()
        {
            var list = new List<string>();
            try
            {
                Init();
                try
                {
                    int n = PortAudio.DeviceCount;
                    for (int i = 0; i < n; i++)
                    {
                        var d = PortAudio.GetDeviceInfo(i);
                        if (d.maxOutputChannels > 0 && !list.Contains(d.name)) list.Add(d.name);
                    }
                }
                finally { Term(); }
            }
            catch { }
            return list;
        }

        /// <summary>Namen aller Aufnahmegeräte (für die Auswahl in den Einstellungen).</summary>
        public static List<string> InputDevices()
        {
            var list = new List<string>();
            try
            {
                Init();
                try
                {
                    int n = PortAudio.DeviceCount;
                    for (int i = 0; i < n; i++)
                    {
                        var d = PortAudio.GetDeviceInfo(i);
                        if (d.maxInputChannels > 0 && !list.Contains(d.name)) list.Add(d.name);
                    }
                }
                finally { Term(); }
            }
            catch { }
            return list;
        }

        /// <summary>
        /// Öffnet das erste Aufnahmegerät, dessen Name <paramref name="nameContains"/> enthält (Groß-/Kleinschreibung egal);
        /// leer = Standardgerät.
        /// </summary>
        public AudioInput(string nameContains, int sampleRate = 48000)
        {
            Init();
            try
            {
                int dev = -1;
                string want = (nameContains ?? "").Trim();
                int n = PortAudio.DeviceCount;
                if (want.Length > 0)
                {
                    // zuerst ein genauer Treffer, dann ein Teil des Namens; unter Windows lieber MME (Index klein, läuft mit 48 kHz überall)
                    for (int i = 0; i < n && dev < 0; i++)
                    {
                        var d = PortAudio.GetDeviceInfo(i);
                        if (d.maxInputChannels > 0 && string.Equals(d.name, want, StringComparison.OrdinalIgnoreCase)) dev = i;
                    }
                    for (int i = 0; i < n && dev < 0; i++)
                    {
                        var d = PortAudio.GetDeviceInfo(i);
                        if (d.maxInputChannels > 0 && d.name.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0) dev = i;
                    }
                    if (dev < 0) throw new InvalidOperationException(Lang.T($"Audio: nessun ingresso «{want}»", $"Audio: no input \"{want}\"", $"Audio: kein Eingang „{want}“"));
                }
                else dev = PortAudio.DefaultInputDevice;
                if (dev < 0) throw new InvalidOperationException(Lang.T("Audio: nessun ingresso", "Audio: no input device", "Audio: kein Eingabegerät"));

                var info = PortAudio.GetDeviceInfo(dev);
                DeviceName = info.name;
                SampleRate = sampleRate;
                _channels = Math.Clamp(info.maxInputChannels, 1, 2);
                var p = new StreamParameters
                {
                    device = dev,
                    channelCount = _channels,
                    sampleFormat = SampleFormat.Float32,
                    suggestedLatency = info.defaultLowInputLatency,
                    hostApiSpecificStreamInfo = IntPtr.Zero,
                };
                _stream = new PortAudioSharp.Stream(p, null, sampleRate, 1024, StreamFlags.ClipOff, OnAudio, IntPtr.Zero);
                _stream.Start();
            }
            catch
            {
                try { _stream?.Dispose(); } catch { }
                _stream = null;
                Term();
                throw;
            }
        }

        private StreamCallbackResult OnAudio(IntPtr input, IntPtr output, uint frameCount, ref StreamCallbackTimeInfo timeInfo, StreamCallbackFlags statusFlags, IntPtr userData)
        {
            if (input == IntPtr.Zero || frameCount == 0) return StreamCallbackResult.Continue;
            int frames = (int)frameCount;
            int total = frames * _channels;
            if (_buf.Length < total) _buf = new float[total];
            Marshal.Copy(input, _buf, 0, total);
            if (_channels == 2)
            {
                // Stereo: Mittelwert (der FT-991A liefert auf beiden Kanälen dasselbe oder links Haupt-RX)
                for (int i = 0; i < frames; i++) _buf[i] = 0.5f * (_buf[2 * i] + _buf[2 * i + 1]);
            }
            var block = new float[frames];
            Array.Copy(_buf, block, frames);
            try { Samples?.Invoke(block, frames, SampleRate); } catch { }
            return StreamCallbackResult.Continue;
        }

        public void Dispose()
        {
            var s = _stream;
            _stream = null;
            if (s == null) return;
            try { s.Stop(); } catch { }
            try { s.Dispose(); } catch { }
            Term();
        }
    }
}
