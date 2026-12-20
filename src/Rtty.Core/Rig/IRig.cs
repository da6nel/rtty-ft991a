// RTTY · FT-991A Edition · DA6NEL — das Funkgerät, wie das Programm es sieht
// Aufbau nach CWKey FT-991A Edition 0.9.9 (Rig/IRadio, IRigControls, ITxMeters), für RTTY zusammengefasst.
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Threading.Tasks;

namespace Rtty.Rig
{
    public interface IRig : IDisposable
    {
        event Action<string>? Log;
        event Action? StateChanged;

        /// <summary>„CAT“, „rigctld“ oder „Audio“.</summary>
        string LinkName { get; }
        string Endpoint { get; }
        string Status { get; }
        bool Connected { get; }
        bool Ready { get; }
        string Device { get; }
        long FreqA { get; }
        /// <summary>MD-Code des FT-991A (8 = DATA-LSB, 6 = RTTY-LSB …), '\0' unbekannt.</summary>
        char ModeCode { get; }
        /// <summary>Betriebsart als Anzeige: „DATA-LSB“ …</summary>
        string ModeName { get; }
        bool Trx { get; }
        /// <summary>S-Meter in dBm (NaN unbekannt).</summary>
        float RxDbm { get; }

        // ---- Messwerte beim Senden (NaN beim Empfang)
        double TxPowerW { get; }
        double TxSwr { get; }
        double TxAlc { get; }

        // ---- Geräteleiste (wie CWKey 0.9.7–0.9.9); unbekannt: 0 bzw. -1
        int FilterHz { get; }
        bool NoiseBlanker { get; }
        bool NoiseReduction { get; }
        bool AutoNotch { get; }
        bool Attenuator { get; }
        /// <summary>0 IPO, 1 AMP1, 2 AMP2.</summary>
        int Preamp { get; }
        int PowerW { get; }
        int MaxPowerW { get; }
        /// <summary>0–255, -1 unbekannt.</summary>
        int RfGain { get; }
        int IfShift { get; }
        bool Tuning { get; }

        void Start();
        Task<bool> SetFreqAsync(long hz);
        /// <summary>DATA-LSB (MD08) einstellen – AFSK wie bei Fldigi.</summary>
        Task<bool> SetDataLsbAsync();
        Task<bool> SetPttAsync(bool tx);
        Task<bool> SetFilterAsync(int hz);
        Task<bool> SetNoiseBlankerAsync(bool on);
        Task<bool> SetNoiseReductionAsync(bool on);
        Task<bool> SetAutoNotchAsync(bool on);
        Task<bool> SetAttenuatorAsync(bool on);
        Task<bool> SetPreampAsync(int level);
        Task<bool> SetPowerAsync(int watt);
        Task<bool> SetRfGainAsync(int value);
        Task<bool> SetIfShiftAsync(int hz);
        Task<bool> StartTuneAsync();
    }

    /// <summary>Gemeinsames für die Verbindungen: Ereignisse, Zustand.</summary>
    public abstract class RigBase : IRig
    {
        public event Action<string>? Log;
        public event Action? StateChanged;
        protected readonly System.Threading.CancellationTokenSource Cts = new();

        public abstract string LinkName { get; }
        public abstract string Endpoint { get; }
        public string Status { get; protected set; } = "";
        public bool Connected { get; protected set; }
        public bool Ready { get; protected set; }
        public string Device { get; protected set; } = "";
        public long FreqA { get; protected set; }
        public char ModeCode { get; protected set; }
        public string ModeName => ModeLabel(ModeCode);
        public bool Trx { get; protected set; }
        public float RxDbm { get; protected set; } = float.NaN;
        public double TxPowerW { get; protected set; } = double.NaN;
        public double TxSwr { get; protected set; } = double.NaN;
        public double TxAlc { get; protected set; } = double.NaN;
        public int FilterHz { get; protected set; }
        public bool NoiseBlanker { get; protected set; }
        public bool NoiseReduction { get; protected set; }
        public bool AutoNotch { get; protected set; }
        public bool Attenuator { get; protected set; }
        public int Preamp { get; protected set; }
        public int PowerW { get; protected set; } = -1;
        public int MaxPowerW => YaesuCat.MaxPowerW(FreqA);
        public int RfGain { get; protected set; } = -1;
        public int IfShift { get; protected set; } = int.MinValue;
        public bool Tuning { get; protected set; }

        public static string ModeLabel(char code) => char.ToUpperInvariant(code) switch
        {
            '1' => "LSB", '2' => "USB", '3' => "CW-U", '4' => "FM", '5' => "AM", '6' => "RTTY-LSB", '7' => "CW-L",
            '8' => "DATA-LSB", '9' => "RTTY-USB", 'A' => "DATA-FM", 'B' => "FM-N", 'C' => "DATA-USB", 'D' => "AM-N", 'E' => "C4FM",
            _ => "—",
        };

        protected void Write(string s) { try { Log?.Invoke(s); } catch { } }
        protected void Changed() { try { StateChanged?.Invoke(); } catch { } }

        /// <summary>
        /// Nach „Trennen“: als getrennt melden. Die Schleife bricht beim Abbrechen vorher ab, ohne Connected zurückzusetzen;
        /// deshalb blieb der Knopf bis 1.0.3 auf „Trennen“ stehen und die alte Frequenz sichtbar.
        /// </summary>
        protected void MarkDisconnected()
        {
            Ready = Connected = false; Trx = false; Tuning = false;
            FreqA = 0; RxDbm = float.NaN; TxPowerW = TxSwr = TxAlc = double.NaN;
            Status = "getrennt (Verbinden: neu verbinden)";
            Changed();
        }

        public abstract void Start();
        public abstract Task<bool> SetFreqAsync(long hz);
        public abstract Task<bool> SetDataLsbAsync();
        public abstract Task<bool> SetPttAsync(bool tx);
        public virtual Task<bool> SetFilterAsync(int hz) => Task.FromResult(false);
        public virtual Task<bool> SetNoiseBlankerAsync(bool on) => Task.FromResult(false);
        public virtual Task<bool> SetNoiseReductionAsync(bool on) => Task.FromResult(false);
        public virtual Task<bool> SetAutoNotchAsync(bool on) => Task.FromResult(false);
        public virtual Task<bool> SetAttenuatorAsync(bool on) => Task.FromResult(false);
        public virtual Task<bool> SetPreampAsync(int level) => Task.FromResult(false);
        public virtual Task<bool> SetPowerAsync(int watt) => Task.FromResult(false);
        public virtual Task<bool> SetRfGainAsync(int value) => Task.FromResult(false);
        public virtual Task<bool> SetIfShiftAsync(int hz) => Task.FromResult(false);
        public virtual Task<bool> StartTuneAsync() => Task.FromResult(false);

        public virtual void Dispose()
        {
            try { Cts.Cancel(); } catch { }
        }
    }

    /// <summary>Ohne Steuerung (nur Audio), z. B. neben N1MM oder wenn kein CAT-Kabel steckt. PTT über VOX des Geräts.</summary>
    public sealed class AudioOnlyRig : RigBase
    {
        public override string LinkName => "Audio";
        public override string Endpoint => "";
        public override void Start() { Connected = Ready = true; Device = "FT-991A (nur Audio)"; Status = "nur Audio, keine Steuerung"; Changed(); }
        public override Task<bool> SetFreqAsync(long hz) => Task.FromResult(false);
        public override Task<bool> SetDataLsbAsync() => Task.FromResult(false);
        public override Task<bool> SetPttAsync(bool tx) { Trx = tx; Changed(); return Task.FromResult(true); }
        public override void Dispose() { base.Dispose(); MarkDisconnected(); }
    }
}
