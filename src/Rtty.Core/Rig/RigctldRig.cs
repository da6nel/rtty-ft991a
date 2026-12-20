// Aus CWKey FT-991A Edition 0.9.9 übernommen (Yaesu/RigctldClient.cs; HF-Sun-SDR, Copyright (C) 2026 IZ0JNY),
// für RTTY angepasst (PKTLSB statt CW, PTT). Hamlib selbst ist nicht enthalten, nur sein Netzprotokoll.
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Rtty.Rig
{
    /// <summary>
    /// FT-991A über Hamlib rigctld (TCP, Standard 127.0.0.1:4532), damit WSJT-X, Log4OM & Co. das Gerät gleichzeitig
    /// nutzen können. rigctld vorher starten, z. B. <c>rigctld -m 1035 -r COM5 -s 38400</c>. Erweitertes Protokoll
    /// («+\befehl»), Antwortende «RPRT n».
    /// </summary>
    public sealed class RigctldRig : RigBase
    {
        private readonly string _host;
        private readonly int _port;
        private readonly SemaphoreSlim _lock = new(1, 1);
        private TcpClient? _tcp;
        private StreamReader? _rd;
        private StreamWriter? _wr;
        private Task? _loop;
        private string _lastError = "";
        private DateTime _tuneStart;

        public RigctldRig(string host, int port = 4532)
        {
            _host = string.IsNullOrWhiteSpace(host) ? "127.0.0.1" : host.Trim();
            _port = port <= 0 ? 4532 : port;
        }

        public override string LinkName => "rigctld";
        public override string Endpoint => $"{_host}:{_port}";
        public override void Start() => _loop ??= Task.Run(LoopAsync);

        private async Task LoopAsync()
        {
            var ct = Cts.Token;
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    Status = $"verbinde mit rigctld {Endpoint} …";
                    Changed();
                    var tcp = new TcpClient { NoDelay = true };
                    using (var cto = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        cto.CancelAfter(4000);
                        await tcp.ConnectAsync(_host, _port, cto.Token);
                    }
                    _tcp = tcp;
                    var ns = tcp.GetStream();
                    _rd = new StreamReader(ns, Encoding.ASCII);
                    _wr = new StreamWriter(ns, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                    Connected = true;
                    _lastError = "";
                    Write($"rigctld verbunden ({Endpoint})");
                    var info = await CmdAsync("get_info");
                    string dev = info.ok ? First(info.lines) : "";
                    Device = dev.Length > 0 && !dev.All(char.IsDigit) ? dev : "FT-991A (rigctld)";
                    await PollAsync(ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    string msg = ex is OperationCanceledException ? "keine Antwort" : ex.Message;
                    if (msg != _lastError)
                    {
                        _lastError = msg;
                        Write($"rigctld {Endpoint}: {msg} – läuft rigctld? (z. B. rigctld -m 1035 -r COM5 -s 38400)");
                    }
                    Status = $"rigctld {Endpoint}: {msg}";
                }
                Close();
                bool was = Ready || Connected;
                Ready = Connected = false;
                if (was) Changed();
                try { await Task.Delay(3000, ct); } catch { break; }
            }
        }

        private void Close()
        {
            try { _tcp?.Close(); } catch { }
            _tcp = null; _rd = null; _wr = null;
        }

        /// <summary>Ein Befehl im erweiterten Protokoll; Zeilen ohne Kopf, ok = «RPRT 0».</summary>
        public async Task<(bool ok, List<string> lines)> CmdAsync(string cmd)
        {
            var wr = _wr; var rd = _rd;
            var lines = new List<string>();
            if (wr == null || rd == null) return (false, lines);
            await _lock.WaitAsync();
            try
            {
                await wr.WriteLineAsync("+\\" + cmd);
                using var cto = new CancellationTokenSource(2000);
                bool first = true;
                string name = cmd.Split(' ')[0];
                while (true)
                {
                    string? l = await rd.ReadLineAsync(cto.Token);
                    if (l == null) throw new IOException("rigctld hat die Verbindung geschlossen");
                    if (l.StartsWith("RPRT", StringComparison.Ordinal))
                    {
                        bool ok = YaesuCat.TryInt(l.Substring(4).Trim(), out int code) && code == 0;
                        return (ok, lines);
                    }
                    if (first && l.StartsWith(name + ":", StringComparison.Ordinal)) { first = false; continue; }
                    first = false;
                    if (l.Length > 0) lines.Add(l);
                }
            }
            finally { _lock.Release(); }
        }

        public static string Value(string line)
        {
            int i = line.IndexOf(':');
            return (i >= 0 ? line.Substring(i + 1) : line).Trim();
        }

        private static string First(List<string> lines) => lines.Count > 0 ? Value(lines[0]) : "";
        private static string Field(List<string> lines, string name)
        {
            foreach (var l in lines) if (l.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase)) return Value(l);
            return First(lines);
        }

        private static bool TryNum(string s, out double v) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);

        /// <summary>Hamlib-Betriebsart → MD-Code des FT-991A.</summary>
        public static char ModeCodeOf(string hamlib) => (hamlib ?? "").Trim().ToUpperInvariant() switch
        {
            "LSB" => '1', "USB" => '2', "CW" => '3', "FM" => '4', "AM" => '5', "RTTY" => '6', "CWR" => '7',
            "PKTLSB" => '8', "RTTYR" => '9', "PKTFM" => 'A', "FMN" => 'B', "PKTUSB" => 'C', "AMN" => 'D', "C4FM" => 'E',
            _ => '\0',
        };

        private async Task PollAsync(CancellationToken ct)
        {
            int tick = 0;
            while (!ct.IsCancellationRequested)
            {
                tick++;
                bool changed = false;
                var f = await CmdAsync("get_freq");
                if (f.ok && TryNum(Field(f.lines, "Frequency"), out double hz) && (long)hz != FreqA) { FreqA = (long)hz; changed = true; }
                var m = await CmdAsync("get_mode");
                if (m.ok)
                {
                    char code = ModeCodeOf(Field(m.lines, "Mode"));
                    if (code != ModeCode) { ModeCode = code; changed = true; }
                    if (TryNum(Field(m.lines, "Passband"), out double pb) && (int)pb != FilterHz) { FilterHz = (int)pb; changed = true; }
                }
                var p = await CmdAsync("get_ptt");
                if (p.ok) { bool tx = Field(p.lines, "PTT") is not ("0" or ""); if (tx != Trx) { Trx = tx; changed = true; if (!tx) TxPowerW = TxSwr = TxAlc = double.NaN; } }
                if (Trx)
                {
                    var po = await CmdAsync("get_level RFPOWER_METER_WATTS");
                    if (po.ok && TryNum(First(po.lines), out double w)) { TxPowerW = w; changed = true; }
                    var sw = await CmdAsync("get_level SWR");
                    if (sw.ok && TryNum(First(sw.lines), out double s)) { TxSwr = s; changed = true; }
                    var alc = await CmdAsync("get_level ALC");
                    if (alc.ok && TryNum(First(alc.lines), out double al)) { TxAlc = Math.Clamp(al, 0, 1); changed = true; }
                }
                else if (tick % 2 == 0)
                {
                    var s = await CmdAsync("get_level STRENGTH");
                    if (s.ok && TryNum(First(s.lines), out double db)) { RxDbm = (float)(-73 + db); changed = true; }
                }
                if (tick % 5 == 3 && !Trx)
                {
                    async Task<bool?> GetFunc(string fn) { var r = await CmdAsync("get_func " + fn); return r.ok ? First(r.lines) == "1" : null; }
                    async Task<double?> GetLevel(string l) { var r = await CmdAsync("get_level " + l); return r.ok && TryNum(First(r.lines), out double v) ? v : null; }
                    if (await GetFunc("NB") is bool nb && nb != NoiseBlanker) { NoiseBlanker = nb; changed = true; }
                    if (await GetFunc("NR") is bool nr && nr != NoiseReduction) { NoiseReduction = nr; changed = true; }
                    if (await GetFunc("ANF") is bool anf && anf != AutoNotch) { AutoNotch = anf; changed = true; }
                    if (await GetLevel("ATT") is double att && (att > 0) != Attenuator) { Attenuator = att > 0; changed = true; }
                    if (await GetLevel("PREAMP") is double pre) { int pa = pre <= 0 ? 0 : pre <= 10 ? 1 : 2; if (pa != Preamp) { Preamp = pa; changed = true; } }
                    if (await GetLevel("RF") is double rg) { int v = (int)Math.Round(Math.Clamp(rg, 0, 1) * 255); if (v != RfGain) { RfGain = v; changed = true; } }
                    if (await GetLevel("RFPOWER") is double rf) { int w = (int)Math.Round(rf * MaxPowerW); if (w != PowerW) { PowerW = w; changed = true; } }
                }
                if (Tuning && (DateTime.UtcNow - _tuneStart).TotalSeconds > 2 && !Trx) { Tuning = false; changed = true; Write("Tuner: fertig"); }
                if (!f.ok && !Ready) throw new IOException("rigctld liefert keine Frequenz – hängt das Funkgerät an rigctld?");
                if (!Ready && FreqA > 0 && ModeCode != '\0')
                {
                    Ready = true; changed = true;
                    Write($"{Device} bereit: {FreqA / 1000.0:0.000} kHz {ModeName}");
                }
                if (Ready) Status = $"{Device} · {FreqA / 1000.0:0.00} kHz {ModeName}{(Trx ? " TX" : "")}";
                if (changed) Changed();
                await Task.Delay(250, ct);
            }
        }

        private async Task<bool> Ok(string cmd)
        {
            try { return (await CmdAsync(cmd)).ok; }
            catch { return false; }
        }

        private static string I(long v) => v.ToString(CultureInfo.InvariantCulture);

        public override Task<bool> SetFreqAsync(long hz)
        {
            if (hz < YaesuCat.MinHz || hz > YaesuCat.MaxHz) return Task.FromResult(false);
            FreqA = hz; Changed();
            return Ok("set_freq " + I(hz));
        }

        public override async Task<bool> SetDataLsbAsync()
        {
            // -1 = Filter nicht ändern (Hamlib 4); ältere Versionen kennen nur 0 = Standardfilter
            if (await Ok("set_mode PKTLSB -1")) return true;
            return await Ok("set_mode PKTLSB 0");
        }

        public override Task<bool> SetPttAsync(bool tx) => Ok(tx ? "set_ptt 1" : "set_ptt 0");
        public override async Task<bool> SetFilterAsync(int hz) { FilterHz = hz; Changed(); return await Ok($"set_mode PKTLSB {I(hz)}"); }
        public override Task<bool> SetNoiseBlankerAsync(bool on) { NoiseBlanker = on; Changed(); return Ok("set_func NB " + (on ? "1" : "0")); }
        public override Task<bool> SetNoiseReductionAsync(bool on) { NoiseReduction = on; Changed(); return Ok("set_func NR " + (on ? "1" : "0")); }
        public override Task<bool> SetAutoNotchAsync(bool on) { AutoNotch = on; Changed(); return Ok("set_func ANF " + (on ? "1" : "0")); }
        public override Task<bool> SetAttenuatorAsync(bool on) { Attenuator = on; Changed(); return Ok("set_level ATT " + (on ? "12" : "0")); }
        public override Task<bool> SetPreampAsync(int level)
        {
            Preamp = Math.Clamp(level, 0, 2); Changed();
            return Ok("set_level PREAMP " + (Preamp == 0 ? "0" : Preamp == 1 ? "10" : "20"));
        }
        public override Task<bool> SetPowerAsync(int watt)
        {
            PowerW = Math.Clamp(watt, 5, MaxPowerW); Changed();
            return Ok("set_level RFPOWER " + (PowerW / (double)MaxPowerW).ToString("0.00", CultureInfo.InvariantCulture));
        }
        public override Task<bool> SetRfGainAsync(int value)
        {
            RfGain = Math.Clamp(value, 0, 255); Changed();
            return Ok("set_level RF " + (RfGain / 255.0).ToString("0.00", CultureInfo.InvariantCulture));
        }
        public override Task<bool> SetIfShiftAsync(int hz) { IfShift = hz; Changed(); return Ok("set_level IF " + I(Math.Clamp(hz, -1000, 1000))); }
        public override async Task<bool> StartTuneAsync()
        {
            if (Trx || Tuning) return false;
            Tuning = true; _tuneStart = DateTime.UtcNow; Changed();
            Write("Tuner: stimmt ab …");
            await Ok("set_func TUNER 1");
            return await Ok("vfo_op TUNE");
        }

        public override void Dispose()
        {
            try { if (Trx) Ok("set_ptt 0").Wait(1000); } catch { }
            base.Dispose();
            try { _loop?.Wait(1500); } catch { }
            Close();
            MarkDisconnected();
        }
    }
}
