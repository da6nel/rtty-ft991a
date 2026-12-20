// Aus CWKey FT-991A Edition 0.9.9 übernommen (Yaesu/Ft991Client.cs; HF-Sun-SDR, Copyright (C) 2026 IZ0JNY),
// für RTTY angepasst: PTT und DATA-LSB statt CW-Textspeicher, Audio getrennt (Audio/).
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Diagnostics;
using System.IO.Ports;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Rtty.Rig
{
    /// <summary>
    /// Yaesu FT-991A (und FT-991) direkt am USB-Kabel: CAT auf der „Enhanced COM Port“-Schnittstelle (z. B. COM5, Menü 031
    /// CAT RATE, Standard 38400 Baud, 8N2 wie in Hamlib), Abfrage alle 200 ms. Die COM-Schnittstelle gehört dann dem
    /// Programm allein; zum Teilen mit anderen Programmen <see cref="RigctldRig"/> nehmen.
    /// </summary>
    public sealed class Ft991Cat : RigBase
    {
        private readonly string _port;
        private readonly int _baud;
        private readonly object _writeLock = new();
        private SerialPort? _sp;
        private Task? _loop;
        private DateTime _lastAnswer = DateTime.MinValue;
        private string _lastError = "";
        private int _shIndex = -1;
        private bool _narrow;
        private DateTime _tuneStart;
        private bool _tuneTx;

        /// <summary>Für Tests: Befehle mitschreiben statt senden.</summary>
        public Action<string>? Sniffer { get; set; }

        public Ft991Cat(string port, int baud = 38400)
        {
            _port = (port ?? "").Trim();
            _baud = baud <= 0 ? 38400 : baud;
        }

        public override string LinkName => "CAT";
        public override string Endpoint => $"{_port} {_baud}";

        public override void Start() => _loop ??= Task.Run(LoopAsync);

        private async Task LoopAsync()
        {
            var ct = Cts.Token;
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    Open();
                    await PollAsync(ct);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    if (ex.Message != _lastError) { _lastError = ex.Message; Write($"CAT: {ex.Message}"); }
                    Status = $"CAT {_port}: {ex.Message}";
                }
                Close();
                bool was = Ready || Connected;
                Ready = Connected = false;
                if (was) Changed();
                try { await Task.Delay(3000, ct); } catch { break; }
            }
        }

        private void Open()
        {
            if (_port.Length == 0) throw new InvalidOperationException("CAT-Schnittstelle nicht eingestellt (⚙ › Funkgerät)");
            Status = $"öffne {_port} …";
            Changed();
            // 8 Datenbits, keine Parität, 2 Stoppbits (Hamlib); RTS an, weil Menü 033 CAT RTS = ENABLE die Antworten sonst zurückhält
            var sp = new SerialPort(_port, _baud, Parity.None, 8, StopBits.Two)
            {
                Handshake = Handshake.None,
                RtsEnable = true,
                DtrEnable = false,
                ReadTimeout = 200,
                WriteTimeout = 1000,
                Encoding = Encoding.ASCII,
            };
            sp.Open();
            _sp = sp;
            Connected = true;
            _lastError = "";
            Write($"CAT offen auf {_port} mit {_baud} Baud");
        }

        private void Close()
        {
            try { _sp?.Close(); } catch { }
            _sp = null;
        }

        /// <summary>Befehl(e) schicken, z. B. «FA;MD0;». false, wenn die Schnittstelle zu ist.</summary>
        public bool Send(string cmd)
        {
            if (Sniffer != null) { Sniffer(cmd); return true; }
            var sp = _sp;
            if (sp == null || !sp.IsOpen) return false;
            try
            {
                lock (_writeLock) sp.Write(cmd);
                return true;
            }
            catch { return false; }
        }

        private readonly StringBuilder _rx = new();

        private async Task PollAsync(CancellationToken ct)
        {
            var sp = _sp!;
            _lastAnswer = DateTime.UtcNow;
            Send("ID;");
            int tick = 0;
            var buf = new byte[256];
            var sw = Stopwatch.StartNew();
            long nextPoll = 0;
            while (!ct.IsCancellationRequested)
            {
                int n = 0;
                if (sp.BytesToRead > 0)
                {
                    try { n = sp.Read(buf, 0, Math.Min(buf.Length, sp.BytesToRead)); }
                    catch (TimeoutException) { }
                }
                for (int i = 0; i < n; i++)
                {
                    char c = (char)buf[i];
                    if (c == ';') { string a = _rx.ToString(); _rx.Clear(); if (a.Length > 0) OnAnswer(a); }
                    else if (c >= ' ' && _rx.Length < 200) _rx.Append(c);
                }
                if (sw.ElapsedMilliseconds >= nextPoll)
                {
                    nextPoll = sw.ElapsedMilliseconds + 200;
                    tick++;
                    // schnell: Frequenz, Betriebsart, Senden; langsamer: der Rest
                    string q = "FA;MD0;TX;";
                    if (tick % 2 == 0 && !Trx) q += "SM0;";
                    // beim Senden: ALC, Leistung und SWR für die Anzeige
                    if (Trx) q += "RM4;RM5;RM6;";
                    // Geräteleiste (jede Sekunde, versetzt)
                    if (tick % 5 == 2 && !Trx) q += "SH0;NA0;NB0;NR0;BC0;RA0;PA0;PC;RG0;IS0;";
                    if (Tuning) { q += "AC;"; if ((DateTime.UtcNow - _tuneStart).TotalSeconds > 20) EndTune(); }
                    if (!Ready && tick % 10 == 0) q += "ID;";
                    if (!Send(q)) throw new InvalidOperationException("Schnittstelle geschlossen");
                    if ((DateTime.UtcNow - _lastAnswer).TotalSeconds > 3)
                    {
                        if (Ready) { Ready = false; Changed(); }
                        if (!Status.Contains("keine Antwort"))
                            Write($"CAT: keine Antwort auf {_port} – Gerät an? Menü 031 CAT RATE = {_baud}? Richtige Schnittstelle (Enhanced COM Port)?");
                        Status = $"CAT {_port}: keine Antwort";
                        _lastAnswer = DateTime.UtcNow;
                    }
                }
                if (n == 0) await Task.Delay(15, ct);
            }
        }

        /// <summary>Eine Antwort ohne «;» auswerten (öffentlich für die Tests).</summary>
        public void OnAnswer(string a)
        {
            if (a.StartsWith("?", StringComparison.Ordinal) || !YaesuCat.Split(a, out string cmd, out string arg)) return;
            _lastAnswer = DateTime.UtcNow;
            bool changed = false;
            switch (cmd)
            {
                case "ID":
                    {
                        string dev = YaesuCat.ModelName(arg.Trim());
                        if (dev != Device) { Device = dev; changed = true; Write($"Funkgerät: {dev}"); }
                        break;
                    }
                case "FA":
                    if (YaesuCat.TryLong(arg, out long fa) && fa != FreqA) { FreqA = fa; changed = true; }
                    break;
                case "MD":
                    if (arg.Length >= 2)
                    {
                        char code = char.ToUpperInvariant(arg[1]);
                        if (code != ModeCode) { ModeCode = code; changed = true; }
                    }
                    break;
                case "TX":
                    if (arg.Length >= 1)
                    {
                        bool tx = arg[0] != '0';
                        if (tx != Trx) { Trx = tx; changed = true; }
                        if (tx && Tuning) _tuneTx = true;
                        if (!tx && Tuning && _tuneTx) EndTune();
                        if (!tx) TxPowerW = TxSwr = TxAlc = double.NaN;
                    }
                    break;
                case "RM":
                    // «RM» + Messgerät (4 ALC, 5 PO, 6 SWR) + Rohwert 000…255
                    if (Trx && arg.Length >= 4 && YaesuCat.TryInt(arg.Substring(1, 3), out int rm))
                    {
                        if (arg[0] == '4') TxAlc = YaesuCat.Alc(rm);
                        else if (arg[0] == '5') TxPowerW = YaesuCat.PowerW(rm);
                        else if (arg[0] == '6') TxSwr = YaesuCat.Swr(rm);
                        changed = true;
                    }
                    break;
                case "SH":
                    if (arg.Length >= 3 && YaesuCat.TryInt(arg.Substring(1, 2), out int sh) && sh != _shIndex) { _shIndex = sh; changed = true; }
                    FilterHz = _shIndex < 0 ? 0 : YaesuCat.WidthHz(_shIndex, IsNarrowMode, _narrow);
                    break;
                case "NA":
                    if (arg.Length >= 2) { bool na = arg[1] == '1'; if (na != _narrow) { _narrow = na; changed = true; } }
                    FilterHz = _shIndex < 0 ? 0 : YaesuCat.WidthHz(_shIndex, IsNarrowMode, _narrow);
                    break;
                case "NB":
                    if (arg.Length >= 2) { bool v = arg[1] == '1'; if (v != NoiseBlanker) { NoiseBlanker = v; changed = true; } }
                    break;
                case "NR":
                    if (arg.Length >= 2) { bool v = arg[1] == '1'; if (v != NoiseReduction) { NoiseReduction = v; changed = true; } }
                    break;
                case "BC":
                    if (arg.Length >= 2) { bool v = arg[1] == '1'; if (v != AutoNotch) { AutoNotch = v; changed = true; } }
                    break;
                case "RA":
                    if (arg.Length >= 2) { bool v = arg[1] != '0'; if (v != Attenuator) { Attenuator = v; changed = true; } }
                    break;
                case "PA":
                    if (arg.Length >= 2 && arg[1] >= '0' && arg[1] <= '2') { int v = arg[1] - '0'; if (v != Preamp) { Preamp = v; changed = true; } }
                    break;
                case "IS":
                    if (arg.Length >= 6 && (arg[1] == '+' || arg[1] == '-') && YaesuCat.TryInt(arg.Substring(2, 4), out int ish))
                    { int v = arg[1] == '-' ? -ish : ish; if (v != IfShift) { IfShift = v; changed = true; } }
                    break;
                case "RG":
                    if (arg.Length >= 4 && YaesuCat.TryInt(arg.Substring(1), out int rg) && rg != RfGain) { RfGain = Math.Clamp(rg, 0, 255); changed = true; }
                    break;
                case "PC":
                    if (YaesuCat.TryInt(arg, out int pc) && pc != PowerW) { PowerW = pc; changed = true; }
                    break;
                case "AC":
                    if (Tuning && arg.Length >= 3 && arg[2] != '2' && (DateTime.UtcNow - _tuneStart).TotalSeconds > 2 && !Trx) EndTune();
                    break;
                case "SM":
                    if (arg.Length >= 4 && YaesuCat.TryInt(arg.Substring(1), out int sm)) { RxDbm = YaesuCat.SMeterDbm(sm); changed = true; }
                    break;
            }
            if (!Ready && FreqA > 0 && ModeCode != '\0')
            {
                Ready = true;
                changed = true;
                if (Device.Length == 0) Device = "Yaesu";
                Write($"{Device} bereit: {FreqA / 1000.0:0.000} kHz {ModeName}");
            }
            if (Ready) Status = $"{Device} {_port} · {FreqA / 1000.0:0.00} kHz {ModeName}{(Trx ? " TX" : "")}";
            if (changed) Changed();
        }

        /// <summary>RTTY/DATA/CW nutzen die schmale Filtertabelle.</summary>
        private bool IsNarrowMode => ModeCode is '3' or '7' or '6' or '9' or '8' or 'C';

        private Task<bool> Do(string cmd) => Task.FromResult(Send(cmd));

        public override Task<bool> SetFreqAsync(long hz)
        {
            if (hz < YaesuCat.MinHz || hz > YaesuCat.MaxHz) return Task.FromResult(false);
            FreqA = hz;
            Changed();
            return Do(YaesuCat.SetFreq('A', hz));
        }

        public override Task<bool> SetDataLsbAsync() => Do("MD08;");
        public override Task<bool> SetPttAsync(bool tx) => Do(tx ? "TX1;" : "TX0;");

        public override Task<bool> SetFilterAsync(int hz)
        {
            bool nar = IsNarrowMode;
            int idx = YaesuCat.WidthIndex(hz, nar);
            bool narrow = nar ? YaesuCat.CwWidths[idx] <= 500 : YaesuCat.SsbWidths[idx] <= 1800;
            _shIndex = idx; _narrow = narrow;
            FilterHz = YaesuCat.WidthHz(idx, nar, narrow);
            Changed();
            // NARROW zuerst, sonst setzt das Gerät die Breite zurück (Hamlib newcat)
            return Do((narrow ? "NA01;" : "NA00;") + "SH0" + idx.ToString("D2", System.Globalization.CultureInfo.InvariantCulture) + ";");
        }

        public override Task<bool> SetNoiseBlankerAsync(bool on) { NoiseBlanker = on; Changed(); return Do(on ? "NB01;" : "NB00;"); }
        public override Task<bool> SetNoiseReductionAsync(bool on) { NoiseReduction = on; Changed(); return Do(on ? "NR01;" : "NR00;"); }
        public override Task<bool> SetAutoNotchAsync(bool on) { AutoNotch = on; Changed(); return Do(on ? "BC01;" : "BC00;"); }
        public override Task<bool> SetAttenuatorAsync(bool on) { Attenuator = on; Changed(); return Do(on ? "RA01;" : "RA00;"); }
        public override Task<bool> SetPreampAsync(int level)
        {
            level = Math.Clamp(level, 0, 2);
            Preamp = level; Changed();
            return Do("PA0" + level + ";");
        }
        public override Task<bool> SetPowerAsync(int watt)
        {
            PowerW = Math.Clamp(watt, 5, MaxPowerW);
            Changed();
            return Do(YaesuCat.SetPower(watt, FreqA));
        }
        public override Task<bool> SetRfGainAsync(int value) { RfGain = Math.Clamp(value, 0, 255); Changed(); return Do(YaesuCat.SetRfGain(RfGain)); }
        public override Task<bool> SetIfShiftAsync(int hz) { IfShift = (int)Math.Round(Math.Clamp(hz, -1000, 1000) / 20.0) * 20; Changed(); return Do(YaesuCat.SetIfShift(IfShift)); }

        /// <summary>Tuner einschalten (AC001) und abstimmen (AC002). Ende: Senden fällt ab oder AC meldet „fertig“, spätestens nach 20 s.</summary>
        public override Task<bool> StartTuneAsync()
        {
            if (Trx || Tuning) return Task.FromResult(false);
            Tuning = true; _tuneTx = false; _tuneStart = DateTime.UtcNow;
            Changed();
            Write("Tuner: stimmt ab …");
            return Do("AC001;AC002;");
        }

        private void EndTune()
        {
            if (!Tuning) return;
            Tuning = false;
            Write(double.IsNaN(TxSwr) ? "Tuner: fertig" : $"Tuner: fertig, SWR {TxSwr:0.0}");
            Changed();
        }

        public override void Dispose()
        {
            // nie im Sendezustand zurücklassen
            try { if (Trx) Send("TX0;"); } catch { }
            base.Dispose();
            try { _loop?.Wait(1500); } catch { }
            Close();
            MarkDisconnected();
        }
    }
}
