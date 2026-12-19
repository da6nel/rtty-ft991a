// Aus CWKey FT-991A Edition 0.9.9 übernommen
// CWKey FT-991A Edition (DA6NEL) — Logbuch bearbeiten: ADIF-Datei lesen und schreiben, Upload-Status, Prüfung vor dem Export
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Rtty.Logging
{
    /// <summary>Ein QSO der ADIF-Datei mit allen Feldern (auch denen, die das Programm nicht kennt).</summary>
    public sealed class LogEntry
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public Dictionary<string, string> Fields { get; } = new(StringComparer.OrdinalIgnoreCase);

        public string Get(string name) => Fields.TryGetValue(name, out var v) ? v : "";

        public void Set(string name, string? value)
        {
            value = (value ?? "").Trim();
            if (value.Length == 0) Fields.Remove(name); else Fields[name.ToUpperInvariant()] = value;
        }

        public string Call { get => Get("CALL").ToUpperInvariant(); set => Set("CALL", (value ?? "").Trim().ToUpperInvariant()); }
        public string Band { get => Get("BAND").ToLowerInvariant(); set => Set("BAND", value); }
        public string Mode => Get("MODE");
        public string RstSent { get => Get("RST_SENT"); set => Set("RST_SENT", value); }
        public string RstRcvd { get => Get("RST_RCVD"); set => Set("RST_RCVD", value); }
        public string Name { get => Get("NAME"); set => Set("NAME", value); }
        public string Qth { get => Get("QTH"); set => Set("QTH", value); }
        public string Locator { get => Get("GRIDSQUARE").ToUpperInvariant(); set => Set("GRIDSQUARE", (value ?? "").Trim().ToUpperInvariant()); }

        public DateTime Utc
        {
            get
            {
                string t = Get("TIME_ON").PadRight(6, '0')[..6];
                return DateTime.TryParseExact(Get("QSO_DATE") + t, "yyyyMMddHHmmss", Inv, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d) ? d : DateTime.MinValue;
            }
            set
            {
                Set("QSO_DATE", value.ToString("yyyyMMdd", Inv));
                Set("TIME_ON", value.ToString("HHmmss", Inv));
            }
        }

        /// <summary>Sendefrequenz in Hz (FREQ in MHz).</summary>
        public long FreqHz
        {
            get => double.TryParse(Get("FREQ"), NumberStyles.Float, Inv, out double mhz) ? (long)Math.Round(mhz * 1e6) : 0;
            set
            {
                Set("FREQ", value > 0 ? (value / 1e6).ToString("0.000000", Inv) : "");
                string b = Adif.Band(value);
                if (b.Length > 0) Set("BAND", b);
            }
        }

        /// <summary>Schlüssel für den Upload-Status: Rufzeichen, Datum, Zeit, Band.</summary>
        public string Key => $"{Call}|{Get("QSO_DATE")}|{Get("TIME_ON").PadRight(6, '0')[..6]}|{Band}";

        public LogEntry Clone()
        {
            var e = new LogEntry();
            foreach (var kv in Fields) e.Fields[kv.Key] = kv.Value;
            return e;
        }

        /// <summary>Ein ADIF-Record mit &lt;EOR&gt;, die bekannten Felder zuerst.</summary>
        public string Record()
        {
            string[] first = { "CALL", "QSO_DATE", "TIME_ON", "QSO_DATE_OFF", "TIME_OFF", "BAND", "FREQ", "BAND_RX", "FREQ_RX", "MODE", "RST_SENT", "RST_RCVD", "STX_STRING", "SRX_STRING", "NAME", "QTH", "GRIDSQUARE", "COMMENT", "STATION_CALLSIGN", "OPERATOR" };
            var sb = new StringBuilder();
            void F(string n, string v)
            {
                if (string.IsNullOrWhiteSpace(v)) return;
                v = v.Trim();
                sb.Append('<').Append(n).Append(':').Append(Encoding.UTF8.GetByteCount(v).ToString(Inv)).Append('>').Append(v).Append(' ');
            }
            foreach (var n in first) if (Fields.TryGetValue(n, out var v)) F(n, v);
            foreach (var kv in Fields) if (Array.IndexOf(first, kv.Key.ToUpperInvariant()) < 0) F(kv.Key.ToUpperInvariant(), kv.Value);
            sb.Append("<EOR>");
            return sb.ToString();
        }
    }

    /// <summary>Das allgemeine Logbuch (ADIF-Datei) zum Ansehen und Bearbeiten.</summary>
    public sealed class LogBook
    {
        public string Path { get; }
        public List<LogEntry> Entries { get; } = new();

        public LogBook(string path) { Path = path; }

        public static LogBook Load(string path)
        {
            var b = new LogBook(path);
            if (!File.Exists(path)) return b;
            foreach (var f in AdifReader.Records(File.ReadAllBytes(path)))
            {
                if (!f.TryGetValue("CALL", out var c) || c.Length == 0) continue;
                var e = new LogEntry();
                foreach (var kv in f) e.Fields[kv.Key.ToUpperInvariant()] = kv.Value;
                b.Entries.Add(e);
            }
            return b;
        }

        public static string ToAdif(IEnumerable<LogEntry> entries)
        {
            var sb = new StringBuilder(Adif.Header);
            foreach (var e in entries) sb.Append(e.Record()).Append('\n');
            return sb.ToString();
        }

        /// <summary>Die ganze Datei neu schreiben (vorher Kopie *.bak).</summary>
        public void Save()
        {
            string? dir = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (File.Exists(Path)) File.Copy(Path, Path + ".bak", true);
            string tmp = Path + ".tmp";
            File.WriteAllText(tmp, ToAdif(Entries), new UTF8Encoding(false));
            File.Move(tmp, Path, true);
        }

        /// <summary>CSV mit Semikolon (für Excel in Deutschland).</summary>
        public static string ToCsv(IEnumerable<LogEntry> entries)
        {
            static string Q(string v) => v.Contains(';') || v.Contains('"') ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
            var sb = new StringBuilder("Datum;UTC;Rufzeichen;Band;Frequenz_MHz;Mode;RST_gesendet;RST_erhalten;Name;QTH;Locator\n");
            foreach (var e in entries)
            {
                var u = e.Utc;
                sb.AppendJoin(';', new[]
                {
                    u == DateTime.MinValue ? "" : u.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), u == DateTime.MinValue ? "" : u.ToString("HH:mm", CultureInfo.InvariantCulture),
                    e.Call, e.Band, e.Get("FREQ"), e.Mode, e.RstSent, e.RstRcvd, e.Name, e.Qth, e.Locator,
                }.Select(Q)).Append('\n');
            }
            return sb.ToString();
        }
    }

    /// <summary>Wie das Hochladen eines QSOs zu einem Dienst ausgegangen ist.</summary>
    public sealed class UploadInfo
    {
        /// <summary>"ok", "fail", "pending" (Änderung wird übertragen) oder leer (nicht gesendet).</summary>
        public string Qrz { get; set; } = "";
        public string QrzMsg { get; set; } = "";
        public string QrzId { get; set; } = "";
        public string Hrd { get; set; } = "";
        public string HrdMsg { get; set; } = "";
    }

    /// <summary>Upload-Status je QSO, neben der ADIF-Datei als *.upload.json.</summary>
    public sealed class UploadState
    {
        private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };
        private readonly object _lock = new();
        public string Path { get; }
        public Dictionary<string, UploadInfo> Items { get; private set; } = new();

        public UploadState(string adifPath) { Path = adifPath + ".upload.json"; }

        public static UploadState Load(string adifPath)
        {
            var u = new UploadState(adifPath);
            try { if (File.Exists(u.Path)) u.Items = JsonSerializer.Deserialize<Dictionary<string, UploadInfo>>(File.ReadAllText(u.Path)) ?? new(); }
            catch { u.Items = new(); }
            return u;
        }

        public UploadInfo Get(string key)
        {
            lock (_lock)
            {
                if (!Items.TryGetValue(key, out var i)) { i = new UploadInfo(); Items[key] = i; }
                return i;
            }
        }

        public bool Has(string key) { lock (_lock) return Items.ContainsKey(key); }

        public void Move(string oldKey, string newKey)
        {
            lock (_lock)
            {
                if (oldKey == newKey || !Items.TryGetValue(oldKey, out var i)) return;
                Items.Remove(oldKey);
                Items[newKey] = i;
            }
        }

        public void Remove(string key) { lock (_lock) Items.Remove(key); }

        public void Save()
        {
            try { lock (_lock) File.WriteAllText(Path, JsonSerializer.Serialize(Items, Json)); } catch { }
        }

        /// <summary>Wie viele QSOs bei mindestens einem Dienst fehlgeschlagen sind.</summary>
        public int Failed() { lock (_lock) return Items.Values.Count(i => i.Qrz == "fail" || i.Hrd == "fail"); }
    }

    /// <summary>Ein Hinweis aus der Prüfung vor dem Export.</summary>
    public sealed record LogIssue(LogEntry Entry, bool Severe, string Text);

    /// <summary>Prüfung vor dem Export: unsichere Rufzeichen, fehlende RST, Doppel-QSOs, Band passt nicht, außerhalb der Lizenz.</summary>
    public static class LogCheck
    {
        private static readonly Regex CallRx = new(@"^([A-Z0-9]{1,4}/)?[A-Z0-9]{1,3}[0-9][A-Z0-9]{0,4}[A-Z](/[A-Z0-9]{1,4})?$", RegexOptions.Compiled);

        public static bool CallLooksValid(string call) => CallRx.IsMatch((call ?? "").Trim().ToUpperInvariant());

        public static List<LogIssue> Run(IReadOnlyList<LogEntry> entries, string? licenseClass)
        {
            var list = new List<LogIssue>();
            foreach (var e in entries)
            {
                string call = e.Call;
                if (call.Contains('?') || !CallLooksValid(call))
                    list.Add(new(e, true, Lang.T("Nominativo incerto o non valido", "Callsign uncertain or invalid", "Rufzeichen unsicher oder ungültig")));
                if (e.RstRcvd.Length == 0)
                    list.Add(new(e, false, Lang.T("Manca l'RST ricevuto", "No RST received entered", "Kein RST erhalten eingetragen")));
                if (e.RstSent.Length == 0)
                    list.Add(new(e, false, Lang.T("Manca l'RST inviato", "No RST sent entered", "Kein RST gesendet eingetragen")));
                long hz = e.FreqHz;
                if (hz > 0 && e.Band.Length > 0 && Adif.Band(hz).Length > 0 && !string.Equals(Adif.Band(hz), e.Band, StringComparison.OrdinalIgnoreCase))
                    list.Add(new(e, true, Lang.T($"La frequenza non è sulla banda {e.Band}", $"Frequency is not on the {e.Band} band", $"Frequenz passt nicht zum Band {e.Band}")));
                if (hz > 0 && Rtty.Rig.License.Normalize(licenseClass).Length > 0 && !Rtty.Rig.License.Check(licenseClass, hz).Allowed)
                    list.Add(new(e, true, Lang.T($"Fuori dalla tua licenza (classe {licenseClass})", $"Outside your licence (class {licenseClass})", $"Außerhalb deiner Lizenz (Klasse {licenseClass})")));
            }
            // dasselbe Rufzeichen auf demselben Band innerhalb von 10 Minuten
            var sorted = entries.Where(e => e.Utc != DateTime.MinValue).OrderBy(e => e.Utc).ToList();
            for (int i = 0; i < sorted.Count; i++)
                for (int j = i + 1; j < sorted.Count && (sorted[j].Utc - sorted[i].Utc).TotalMinutes <= 10; j++)
                    if (AdifReader.Base(sorted[i].Call) == AdifReader.Base(sorted[j].Call) && sorted[i].Band == sorted[j].Band)
                    {
                        int min = (int)Math.Round((sorted[j].Utc - sorted[i].Utc).TotalMinutes);
                        list.Add(new(sorted[j], false, Lang.T($"Possibile doppio ({sorted[i].Utc:HH:mm} e {sorted[j].Utc:HH:mm})", $"Possible duplicate ({sorted[i].Utc:HH:mm} and {sorted[j].Utc:HH:mm})", $"Möglicher Doppeleintrag ({sorted[i].Utc:HH:mm} und {sorted[j].Utc:HH:mm}, {min} min)")));
                    }
            return list;
        }
    }
}
