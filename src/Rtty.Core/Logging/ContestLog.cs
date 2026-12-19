// RTTY · FT-991A Edition · DA6NEL — Contest-Logbuch mit laufender Nummer, Cabrillo 3.0 (Mode RY) und ADIF
// Aufbau aus CWKey FT-991A Edition 0.9.9 (ContestLog.cs) übernommen und für RTTY angepasst
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Rtty.Logging
{
    /// <summary>Ein Contest-QSO: gesendeter und erhaltener Austausch als Wörter („042“, „14 NY“).</summary>
    public sealed record ContestQso(DateTime Utc, long FreqHz, string Call, string RstSent, string ExchSent, string RstRcvd, string ExchRcvd, int Nr)
    {
        public string Band => Adif.Band(FreqHz);
    }

    /// <summary>Vorgaben eines RTTY-Contests: Name, Cabrillo-Kennung, was gesendet wird, wie viele Teile zurückkommen.</summary>
    public sealed record ContestPreset(string Key, string Title, string CabrilloId, bool Nr, bool Zone, bool Time, int RcvdFields, string Hint)
    {
        public static readonly IReadOnlyList<ContestPreset> All = new[]
        {
            new ContestPreset("okdx", "OK DX RTTY Contest", "OK-DX-RTTY", true, false, false, 1, "599 + laufende Nummer (OK/OM geben ihren Bezirk)"),
            new ContestPreset("cqww", "CQ WW RTTY DX Contest", "CQ-WW-RTTY", false, true, false, 2, "599 + CQ-Zone (W/VE dazu Staat/Provinz)"),
            new ContestPreset("arrl", "ARRL RTTY Roundup", "ARRL-RTTY", true, false, false, 1, "599 + laufende Nummer (W/VE geben Staat/Provinz)"),
            new ContestPreset("bartg", "BARTG HF RTTY Contest", "BARTG-RTTY", true, false, true, 2, "599 + laufende Nummer + Uhrzeit (UTC, 4-stellig)"),
            new ContestPreset("serial", "Allgemein: RST + Nummer", "", true, false, false, 1, "599 + laufende Nummer"),
        };

        public static ContestPreset Find(string? key) => All.FirstOrDefault(p => p.Key == key) ?? All[^1];
    }

    /// <summary>Kopfzeilen für Cabrillo 3.0.</summary>
    public sealed class CabrilloHeader
    {
        public string Contest { get; set; } = "";
        public string Callsign { get; set; } = "";
        public string Operator { get; set; } = "SINGLE-OP";
        public string Assisted { get; set; } = "NON-ASSISTED";
        public string Band { get; set; } = "ALL";
        public string Power { get; set; } = "LOW";
        public string Mode { get; set; } = "RTTY";
        public string Transmitter { get; set; } = "ONE";
        public string Grid { get; set; } = "";
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public string CreatedBy { get; set; } = "";
    }

    /// <summary>
    /// Contest-Logbuch als ADIF-Datei (eine Datei je Contest): STX = laufende Nummer, STX_STRING/SRX_STRING = gesendeter und
    /// erhaltener Austausch, CONTEST_ID = Cabrillo-Kennung. Export als Cabrillo 3.0 für den Upload beim Veranstalter.
    /// </summary>
    public sealed class ContestLog
    {
        private readonly List<ContestQso> _qsos = new();
        public string Path { get; }
        public IReadOnlyList<ContestQso> Qsos => _qsos;

        public ContestLog(string path) { Path = path; }

        /// <summary>Standardordner: Dokumente › RTTY-FT991A › Contest.</summary>
        public static string Folder => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "RTTY-FT991A", "Contest");

        public static string NewPath(string contestId, DateTime utc)
        {
            string id = string.IsNullOrWhiteSpace(contestId) ? "CONTEST" : contestId;
            foreach (char c in System.IO.Path.GetInvalidFileNameChars()) id = id.Replace(c, '_');
            return System.IO.Path.Combine(Folder, $"{id}_{utc:yyyy-MM-dd_HHmm}.adi");
        }

        public static ContestLog Load(string path)
        {
            var log = new ContestLog(path);
            try
            {
                if (File.Exists(path))
                    foreach (var f in AdifReader.Records(File.ReadAllBytes(path))) if (FromAdif(f) is { } q) log._qsos.Add(q);
            }
            catch { }
            log._qsos.Sort((a, b) => a.Utc.CompareTo(b.Utc));
            return log;
        }

        private static string Get(Dictionary<string, string> f, string k) => f.TryGetValue(k, out var v) ? v : "";

        public static ContestQso? FromAdif(Dictionary<string, string> f)
        {
            string call = Get(f, "CALL").ToUpperInvariant();
            if (call.Length == 0) return null;
            DateTime.TryParseExact(Get(f, "QSO_DATE") + Get(f, "TIME_ON").PadRight(6, '0')[..6], "yyyyMMddHHmmss", CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc);
            double.TryParse(Get(f, "FREQ"), NumberStyles.Float, CultureInfo.InvariantCulture, out double mhz);
            int.TryParse(Get(f, "STX"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int nr);
            return new ContestQso(utc, (long)Math.Round(mhz * 1e6), call, Get(f, "RST_SENT"), Get(f, "STX_STRING"), Get(f, "RST_RCVD"), Get(f, "SRX_STRING"), nr);
        }

        public static string AdifRecord(ContestQso q, string myCall, string contestId)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            void F(string n, string? v)
            {
                if (string.IsNullOrWhiteSpace(v)) return;
                v = v.Trim();
                sb.Append('<').Append(n).Append(':').Append(Encoding.UTF8.GetByteCount(v).ToString(inv)).Append('>').Append(v).Append(' ');
            }
            F("CALL", q.Call);
            F("QSO_DATE", q.Utc.ToString("yyyyMMdd", inv));
            F("TIME_ON", q.Utc.ToString("HHmmss", inv));
            F("BAND", q.Band);
            F("FREQ", (q.FreqHz / 1e6).ToString("0.000000", inv));
            F("MODE", "RTTY");
            F("RST_SENT", q.RstSent);
            F("RST_RCVD", q.RstRcvd);
            if (q.Nr > 0) F("STX", q.Nr.ToString(inv));
            F("STX_STRING", q.ExchSent);
            F("SRX_STRING", q.ExchRcvd);
            F("CONTEST_ID", contestId);
            F("STATION_CALLSIGN", myCall.ToUpperInvariant());
            sb.Append("<EOR>");
            return sb.ToString();
        }

        public void Add(ContestQso q, string myCall, string contestId)
        {
            string? dir = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (!File.Exists(Path)) File.WriteAllText(Path, Adif.Header, new UTF8Encoding(false));
            _qsos.Add(q);
            Adif.AppendToFile(AdifRecord(q, myCall, contestId), Path);
        }

        /// <summary>Einträge löschen und Datei neu schreiben (vorher .bak).</summary>
        public void Remove(IEnumerable<ContestQso> qsos, string myCall, string contestId)
        {
            foreach (var q in qsos.ToList()) _qsos.Remove(q);
            Save(myCall, contestId);
        }

        public void Save(string myCall, string contestId)
        {
            string? dir = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (File.Exists(Path)) File.Copy(Path, Path + ".bak", true);
            File.WriteAllText(Path, ToAdif(myCall, contestId), new UTF8Encoding(false));
        }

        /// <summary>Doppelt: dieselbe Station (ohne /P usw.) schon auf diesem Band gearbeitet.</summary>
        public bool IsDupe(string call, long freqHz)
        {
            string b = AdifReader.Base(call), band = Adif.Band(freqHz);
            return _qsos.Any(q => AdifReader.Base(q.Call) == b && q.Band == band);
        }

        public int RatePerHour(DateTime nowUtc) => _qsos.Count(q => (nowUtc - q.Utc).TotalMinutes <= 60);

        /// <summary>Cabrillo 3.0 mit Mode „RY“ in den QSO-Zeilen.</summary>
        public static string ToCabrillo(CabrilloHeader h, IEnumerable<ContestQso> qsos, int sentFields, int rcvdFields)
        {
            var sb = new StringBuilder();
            void T(string tag, string? v) => sb.Append(tag).Append(": ").Append(v ?? "").Append("\r\n");
            T("START-OF-LOG", "3.0");
            T("CREATED-BY", h.CreatedBy);
            T("CONTEST", h.Contest);
            T("CALLSIGN", h.Callsign);
            T("CATEGORY-OPERATOR", h.Operator);
            T("CATEGORY-ASSISTED", h.Assisted);
            T("CATEGORY-BAND", h.Band);
            T("CATEGORY-POWER", h.Power);
            T("CATEGORY-MODE", h.Mode);
            T("CATEGORY-TRANSMITTER", h.Transmitter);
            if (h.Grid.Length > 0) T("GRID-LOCATOR", h.Grid);
            T("OPERATORS", h.Callsign);
            T("NAME", h.Name);
            T("EMAIL", h.Email);
            foreach (var q in qsos.OrderBy(x => x.Utc)) sb.Append(QsoLine(q, h.Callsign, sentFields, rcvdFields)).Append("\r\n");
            sb.Append("END-OF-LOG:\r\n");
            return sb.ToString();
        }

        /// <summary>Eine QSO-Zeile (öffentlich für die Tests).</summary>
        public static string QsoLine(ContestQso q, string myCall, int sentFields, int rcvdFields)
        {
            var inv = CultureInfo.InvariantCulture;
            long khz = (long)Math.Round(q.FreqHz / 1000.0);
            var sb = new StringBuilder("QSO: ");
            sb.Append(khz.ToString(inv).PadLeft(5)).Append(" RY ").Append(q.Utc.ToString("yyyy-MM-dd HHmm", inv)).Append(' ');
            sb.Append(myCall.ToUpperInvariant().PadRight(13)).Append(' ').Append(Rst(q.RstSent)).Append(' ').Append(Fields(q.ExchSent, sentFields)).Append(' ');
            sb.Append(q.Call.ToUpperInvariant().PadRight(13)).Append(' ').Append(Rst(q.RstRcvd)).Append(' ').Append(Fields(q.ExchRcvd, rcvdFields));
            return sb.ToString().TrimEnd();
        }

        private static string Rst(string r) => (string.IsNullOrWhiteSpace(r) ? "599" : r.Trim().ToUpperInvariant()).PadRight(3);

        /// <summary>Austausch in Spalten: Zahlen 4, anderes 6 Zeichen breit; fehlende Teile „-“.</summary>
        private static string Fields(string exch, int count)
        {
            var w = (exch ?? "").ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            while (w.Count < count) w.Add("-");
            if (w.Count > count && count > 0) { w[count - 1] = string.Join(' ', w.Skip(count - 1)); w.RemoveRange(count, w.Count - count); }
            var sb = new StringBuilder();
            for (int i = 0; i < w.Count; i++)
            {
                bool num = w[i].All(char.IsDigit);
                sb.Append(w[i].PadRight(num ? 4 : 6));
                if (i < w.Count - 1) sb.Append(' ');
            }
            return sb.ToString();
        }

        public string ToAdif(string myCall, string contestId)
        {
            var sb = new StringBuilder(Adif.Header);
            foreach (var q in _qsos) sb.Append(AdifRecord(q, myCall, contestId)).Append('\n');
            return sb.ToString();
        }
    }

    /// <summary>ADIF lesen (aus CWKey FT-991A Edition 0.9.9, AdifReader.cs).</summary>
    public static class AdifReader
    {
        /// <summary>Rufzeichen ohne Zusätze: DL1ABC/P → DL1ABC, OE/DL1ABC → DL1ABC.</summary>
        public static string Base(string call)
        {
            string best = "";
            foreach (var p in (call ?? "").Trim().ToUpperInvariant().Split('/', StringSplitOptions.RemoveEmptyEntries))
                if (p.Length > best.Length) best = p;
            return best;
        }

        public static IEnumerable<Dictionary<string, string>> Records(byte[] data)
        {
            var f = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int i = 0;
            bool header = Array.IndexOf(data, (byte)'<') > 0;
            while (i < data.Length)
            {
                int lt = Array.IndexOf(data, (byte)'<', i);
                if (lt < 0) break;
                int gt = Array.IndexOf(data, (byte)'>', lt + 1);
                if (gt < 0) break;
                string tag = Encoding.ASCII.GetString(data, lt + 1, gt - lt - 1);
                string[] parts = tag.Split(':');
                string name = parts[0].Trim().ToUpperInvariant();
                i = gt + 1;
                if (name == "EOH") { header = false; f.Clear(); continue; }
                if (name == "EOR")
                {
                    if (!header && f.Count > 0) yield return f;
                    f = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    continue;
                }
                if (parts.Length < 2 || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int len) || len < 0) continue;
                len = Math.Min(len, data.Length - i);
                f[name] = Encoding.UTF8.GetString(data, i, len).Trim();
                i += len;
            }
        }
    }
}
