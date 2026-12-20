// RTTY · FT-991A Edition · DA6NEL — verbindet Funkgerät, Audio, Decoder und Sender
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Rtty.Audio;
using Rtty.Data;
using Rtty.Decoding;
using Rtty.Dsp;
using Rtty.Native;
using Rtty.Rig;
using Rtty.Settings;

namespace Rtty
{
    /// <summary>
    /// Der Betrieb ohne Oberfläche: Empfangsaudio (48 kHz) → 11.025 Hz → Decoder A, B, C → Abstimmung → Kontextkorrektur;
    /// Senden: PTT per CAT, DATA-LSB, AFSK in die Soundkarte. <see cref="Tick"/> wird vom GUI-Thread zehnmal je Sekunde
    /// aufgerufen und liefert alles Neue.
    /// </summary>
    public sealed class Station : IDisposable
    {
        public const int AudioRate = 48000;

        private readonly object _audioLock = new();
        private AppSettings _s;
        private RttyEngine? _engine;
        private AudioInput? _in;
        private AudioOutput? _out;
        private StreamResampler? _rs;
        private AfskTransmitter? _tx;
        private readonly CharVoter _voter = new();
        private readonly ContextCorrector _fix = new();
        private readonly StringBuilder _echo = new();
        private float[] _txBuf = new float[4096];
        private volatile bool _txOn, _txEnd;
        private DateTime _txStart;
        private double _lastVoteT;
        private float _peak;
        public WaterfallFeed Waterfall { get; } = new(RttyEngine.SampleRate);

        public IRig Rig { get; private set; } = new AudioOnlyRig();
        public CtyDat? Cty { get; private set; }

        public event Action<string>? Log;

        /// <summary>Neue Zeichen der einzelnen Decoder (für die Bit-Balken und den Vergleich).</summary>
        public event Action<DecoderId, List<DecodedChar>>? Raw;
        /// <summary>Neue Stellen nach der Abstimmung.</summary>
        public event Action<List<VotedChar>>? Voted;
        /// <summary>Fertig geprüfter Text fürs Hauptfenster.</summary>
        public event Action<List<ShownChar>>? Shown;
        /// <summary>Gesendete Zeichen (Echo).</summary>
        public event Action<string>? Sent;
        public event Action<bool>? TxChanged;

        public EngineStatus Status { get; private set; }
        public bool Transmitting => _txOn;
        public string AudioError { get; private set; } = "";
        public ContextCorrector Corrector => _fix;
        public CharVoter Voter => _voter;

        public Station(AppSettings s)
        {
            _s = s;
            try { Cty = CtyDat.Load(); _fix.Cty = Cty; } catch (Exception ex) { Write("cty.dat: " + ex.Message); }
        }

        private void Write(string s) { try { Log?.Invoke(s); } catch { } }

        /// <summary>Alles (neu) starten: Decoder, Funkgerät, Audio.</summary>
        public void Start(AppSettings s)
        {
            _s = s;
            StopAudio();
            try { Rig.Dispose(); } catch { }
            try
            {
                _engine ??= new RttyEngine(threaded: true);
                ApplyRtty();
            }
            catch (Exception ex)
            {
                Write("Decoder: " + ex.Message + " (rttyeng.dll neben dem Programm?)");
            }

            Rig = s.Link switch
            {
                CatLink.Serial => new Ft991Cat(s.CatPort, s.CatBaud),
                CatLink.Rigctld => new RigctldRig(s.RigctldHost, s.RigctldPort),
                _ => new AudioOnlyRig(),
            };
            Rig.Log += Write;
            bool dataSet = false;
            Rig.StateChanged += () =>
            {
                if (!dataSet && Rig.Ready && _s.AutoDataLsb && Rig.ModeCode != '8')
                {
                    dataSet = true;
                    _ = Rig.SetDataLsbAsync();
                    Write("Betriebsart: DATA-LSB (AFSK)");
                }
            };
            Rig.Start();
            StartAudio();
        }

        /// <summary>Mark, Shift, Baud, AFC … an die Decoder geben (Decoder beginnen neu).</summary>
        public void ApplyRtty()
        {
            if (_engine == null) return;
            var p = EngineParams.Default;
            p.Mark = _s.Mark;
            p.Space = _s.Mark + _s.Shift;   // DATA-LSB: Mark (höhere HF) ist im Audio der tiefere Ton, wie MMTTY 2125/2295
            p.Baud = _s.Baud;
            p.Afc = _s.Afc ? 1 : 0;
            p.Rev = _s.Reverse ? 1 : 0;
            p.Uos = _s.UnshiftOnSpace ? 1 : 0;
            p.DeepOn = _s.DeepDecoder ? 1 : 0;
            p.DeepLowCpu = _s.DeepLowCpu ? 1 : 0;
            _engine.SetParams(p);
            _voter.Clear();
            _voter.Baud = _s.Baud;
            _fix.Enabled = _s.ContextCorrection;
            lock (_audioLock)
            {
                _tx?.Dispose();
                _tx = new AfskTransmitter(AudioRate, _s.Mark, _s.Mark + _s.Shift, _s.Baud, _s.TxLevel, 0.15, 0.05, _s.UnshiftOnSpace ? 1 : 0);
            }
        }

        private void StartAudio()
        {
            AudioError = "";
            // Test ohne Funkgerät: RTTY_WAV=datei.wav spielt einen Mitschnitt (11025 Hz mono) in Echtzeit ein
            string? wav = Environment.GetEnvironmentVariable("RTTY_WAV");
            if (!string.IsNullOrEmpty(wav) && System.IO.File.Exists(wav)) { PlayFile(wav); return; }
            try
            {
                _in = new AudioInput(_s.AudioIn, AudioRate);
                _rs = new StreamResampler(AudioRate, RttyEngine.SampleRate);
                _in.Samples += OnAudio;
                Write($"Audio-Eingang: {_in.DeviceName}");
            }
            catch (Exception ex) { AudioError = ex.Message; Write(ex.Message); }
            try
            {
                _out = new AudioOutput(_s.AudioOut, AudioRate) { Render = RenderTx };
                Write($"Audio-Ausgang: {_out.DeviceName}");
            }
            catch (Exception ex) { AudioError = ex.Message; Write(ex.Message); }
        }

        private CancellationTokenSource? _play;

        private void PlayFile(string path)
        {
            var (x, rate) = WavFile.ReadMono(path);
            Write($"Wiedergabe: {System.IO.Path.GetFileName(path)} ({x.Length / (double)rate:0} s)");
            var cts = _play = new CancellationTokenSource();
            new Thread(() =>
            {
                const int B = 512;
                var buf = new float[B];
                var sw = System.Diagnostics.Stopwatch.StartNew();
                long done = 0;
                while (!cts.IsCancellationRequested)
                {
                    for (int i = 0; i + B <= x.Length && !cts.IsCancellationRequested; i += B)
                    {
                        Array.Copy(x, i, buf, 0, B);
                        var e = _engine;
                        if (e != null) e.Push(buf, B);
                        Waterfall.Push(buf, B);
                        done += B;
                        int wait = (int)(done * 1000 / rate - sw.ElapsedMilliseconds);
                        if (wait > 0) Thread.Sleep(wait);
                    }
                }
            }) { IsBackground = true, Name = "wav" }.Start();
        }

        /// <summary>„Trennen“: Funkgerät trennen und Audio anhalten, damit auch Wasserfall und Decoder stehen bleiben.</summary>
        public void Disconnect()
        {
            StopAudio();
            try { Rig.Dispose(); } catch { }
        }

        private void StopAudio()
        {
            _play?.Cancel(); _play = null;
            try { _in?.Dispose(); } catch { }
            try { _out?.Dispose(); } catch { }
            _in = null; _out = null;
        }

        private void OnAudio(float[] x, int n, int rate)
        {
            var e = _engine;
            var rs = _rs;
            if (e == null || rs == null) return;
            float pk = 0;
            for (int i = 0; i < n; i++) { float a = Math.Abs(x[i]); if (a > pk) pk = a; }
            if (pk > _peak) _peak = pk;
            var y = rs.Process(x, n);
            e.Push(y, y.Length);
            Waterfall.Push(y, y.Length);
            lock (_recLock) _rec?.Write(y, y.Length);
        }

        // ================================================================ Aufnahme

        private readonly object _recLock = new();
        private WavRecorder? _rec;

        /// <summary>Empfangsaudio (11025 Hz, wie es die Decoder sehen) als WAV mitschneiden – für die Testbank.</summary>
        public bool ToggleRecording(out string path)
        {
            lock (_recLock)
            {
                if (_rec != null)
                {
                    path = _rec.Path;
                    _rec.Dispose();
                    _rec = null;
                    return false;
                }
                string dir = System.IO.Path.Combine(AppSettings.Folder, "Aufnahmen");
                System.IO.Directory.CreateDirectory(dir);
                path = System.IO.Path.Combine(dir, $"rtty-{DateTime.UtcNow:yyyyMMdd-HHmmss}Z.wav");
                _rec = new WavRecorder(path, RttyEngine.SampleRate);
                return true;
            }
        }

        public bool Recording { get { lock (_recLock) return _rec != null; } }

        // ================================================================ Empfang

        /// <summary>Zehnmal je Sekunde vom GUI-Thread: neue Zeichen holen, abstimmen, prüfen.</summary>
        public void Tick()
        {
            var e = _engine;
            if (e == null) return;
            for (int d = 0; d < 3; d++)
            {
                var list = e.Take((DecoderId)d);
                if (list.Count == 0) continue;
                _voter.Add(list);
                try { Raw?.Invoke((DecoderId)d, list); } catch { }
            }
            var st = e.Status();
            Status = st;
            _voter.SnrDb = st.SnrDb;
            _voter.DeepActive = st.DeepState == 1;
            _voter.DeepLag = st.DeepLag;
            var voted = _voter.Drain(st.Time);
            if (voted.Count > 0)
            {
                _lastVoteT = st.Time;
                try { Voted?.Invoke(voted); } catch { }
                var shown = new List<ShownChar>();
                foreach (var v in voted) shown.AddRange(_fix.Feed(v));
                if (shown.Count > 0) try { Shown?.Invoke(shown); } catch { }
            }
            else if (st.Time - _lastVoteT > 1.5)
            {
                // angefangenes Wort nach einer Pause zeigen
                var rest = _fix.FlushWord();
                if (rest.Count > 0) try { Shown?.Invoke(rest); } catch { }
                _lastVoteT = st.Time;
            }
            string echo;
            lock (_echo) { echo = _echo.ToString(); _echo.Clear(); }
            if (echo.Length > 0) try { Sent?.Invoke(echo); } catch { }
            if (_txOn && (DateTime.UtcNow - _txStart).TotalSeconds > _s.TxTimeoutS)
            {
                Write($"Senden nach {_s.TxTimeoutS} s abgebrochen (Sicherheitsabschaltung, ⚙ › RTTY)");
                Abort();
            }
        }

        /// <summary>Eingangspegel seit dem letzten Aufruf (0…1).</summary>
        public float TakePeak() { float p = _peak; _peak = 0; return p; }

        public bool Spectrum(float[] bins) => _engine?.Spectrum(bins) ?? false;

        /// <summary>Mark-Ton per Klick in den Wasserfall setzen (Space = Mark + Shift).</summary>
        public void SetMark(double hz, AppSettings s)
        {
            _s = s;
            _s.Mark = Math.Clamp(Math.Round(hz), 300, 3000);
            ApplyRtty();
        }

        // ================================================================ Senden

        /// <summary>Text senden. Läuft schon eine Sendung, wird er angehängt.</summary>
        public async Task SendAsync(string text, bool endAfter = true)
        {
            if (_tx == null || string.IsNullOrEmpty(text)) return;
            lock (_audioLock) _tx.Put(text);
            _txEnd = endAfter;
            if (_txOn) return;
            if (_out == null) { Write("Senden: kein Audio-Ausgang (⚙ › Audio)"); return; }
            if (_s.AutoDataLsb && Rig.ModeCode != '8') await Rig.SetDataLsbAsync();
            _engine?.SetTx(true);
            await Rig.SetPttAsync(true);
            await Task.Delay(60);    // Umschaltzeit des Senders
            _txStart = DateTime.UtcNow;
            lock (_audioLock) _tx.Start();
            _txOn = true;
            try { TxChanged?.Invoke(true); } catch { }
        }

        /// <summary>Weiter senden, Text folgt (Leerlauf, bis <see cref="FinishTx"/>).</summary>
        public void HoldTx() => _txEnd = false;
        /// <summary>Nach dem restlichen Text aufhören.</summary>
        public void FinishTx() => _txEnd = true;

        /// <summary>Sofort aufhören (Esc).</summary>
        public void Abort()
        {
            lock (_audioLock) _tx?.Abort();
            if (_txOn) _ = EndTxAsync();
        }

        public int Pending => _tx?.Pending ?? 0;

        private void RenderTx(float[] buf, int n)
        {
            if (!_txOn) return;
            bool on;
            lock (_audioLock)
            {
                if (_tx == null) return;
                if (_txBuf.Length < n) _txBuf = new float[n];
                var sb = new StringBuilder();
                on = _tx.Render(buf, n, _txEnd, sb);
                if (sb.Length > 0) lock (_echo) _echo.Append(sb);
            }
            if (!on && _txOn) { _txOn = false; _ = EndTxAsync(); }
        }

        private async Task EndTxAsync()
        {
            _txOn = false;
            await Task.Delay(80);
            await Rig.SetPttAsync(false);
            await Task.Delay(150);
            _engine?.SetTx(false);
            try { TxChanged?.Invoke(false); } catch { }
        }

        public void Dispose()
        {
            lock (_recLock) { _rec?.Dispose(); _rec = null; }
            try { if (_txOn) Rig.SetPttAsync(false).Wait(500); } catch { }
            StopAudio();
            try { Rig.Dispose(); } catch { }
            _engine?.Dispose();
            _tx?.Dispose();
        }
    }
}
