// RTTY · FT-991A Edition · DA6NEL — Aktionen/Diplome mit Sonderstationen (z. B. WWA 01/2027):
// Zeitraum, Bänder, Betriebsart, Rufzeichenliste mit Platzhaltern, Wertung einmal pro Tag/Band/Betriebsart.
// Aus CWKey FT-991A Edition 0.9.11 übernommen; gleiches Dateiformat, Wertung hier für RTTY (Digi-Klasse der WWA-Regeln).
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Rtty.Logging
{
    public sealed class AwardStation
    {
        public string Call { get; set; } = "";
        public string Country { get; set; } = "";
    }

    public sealed class AwardAction
    {
        /// <summary>Dateiformat: 0 = erste Testversion (Liste mit Platzhaltern wie HI?WWA), 1 = einzelne Rufzeichen.</summary>
        public int Format { get; set; }
        public string Name { get; set; } = "WWA 01/2027";
        public string Url { get; set; } = "https://hamaward.cloud/wwa";
        /// <summary>Beginn und Ende in UTC (einschließlich).</summary>
        public DateTime FromUtc { get; set; } = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public DateTime ToUtc { get; set; } = new(2027, 1, 31, 23, 59, 59, DateTimeKind.Utc);
        /// <summary>Betriebsart(en), z. B. „CW“ oder „RTTY“.</summary>
        public List<string> Modes { get; set; } = new() { "RTTY" };
        /// <summary>Bänder im ADIF-Format („80m“ …).</summary>
        public List<string> Bands { get; set; } = new() { "80m", "40m", "20m", "15m", "10m" };
        /// <summary>Punkte je gültigem QSO pro Betriebsart.</summary>
        public Dictionary<string, int> Points { get; set; } = new(StringComparer.OrdinalIgnoreCase) { ["CW"] = 10, ["SSB"] = 5, ["RTTY"] = 5, ["PSK"] = 5, ["FT8"] = 2, ["FT4"] = 2 };
        /// <summary>Diplomstufen (Punkte) für die Fortschrittsanzeige: WWA 2027, Klasse DIGI (hamaward.cloud/wwa/rules).</summary>
        public List<int> Levels { get; set; } = new() { 400, 800, 1500 };
        public List<string> LevelNames { get; set; } = new() { "Bronze", "Silber", "Gold" };
        /// <summary>Rufzeichen; Platzhalter: ? = ein Zeichen, * = beliebig viele (z. B. SN?WWA).</summary>
        public List<AwardStation> Stations { get; set; } = new();

        [JsonIgnore] private List<(Regex rx, AwardStation st)>? _rx;

        public bool IsRunning(DateTime utc) => utc >= FromUtc && utc <= ToUtc;

        /// <summary>Gehört das Rufzeichen zur Liste? /P, /M usw. werden abgeschnitten.</summary>
        public AwardStation? Match(string call)
        {
            if (string.IsNullOrWhiteSpace(call)) return null;
            string c = call.Trim().ToUpperInvariant();
            int slash = c.IndexOf('/');
            if (slash > 0)
            {
                // Präfix/Rufzeichen oder Rufzeichen/Suffix: den längeren Teil nehmen
                var parts = c.Split('/');
                c = parts.OrderByDescending(p => p.Length).First();
            }
            _rx ??= Stations.Where(s => s.Call.Trim().Length > 0)
                .Select(s => (new Regex("^" + Regex.Escape(s.Call.Trim().ToUpperInvariant()).Replace(@"\?", ".").Replace(@"\*", ".*") + "$", RegexOptions.CultureInvariant), s))
                .ToList();
            foreach (var (rx, st) in _rx) if (rx.IsMatch(c)) return st;
            return null;
        }

        public void Changed() => _rx = null;

        public int PointsFor(string mode) => Points.TryGetValue(mode, out int p) ? p : 0;

        private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

        public static AwardAction Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var a = JsonSerializer.Deserialize<AwardAction>(File.ReadAllText(path), Json);
                    if (a != null)
                    {
                        a.FromUtc = DateTime.SpecifyKind(a.FromUtc, DateTimeKind.Utc);
                        a.ToUtc = DateTime.SpecifyKind(a.ToUtc, DateTimeKind.Utc);
                        a.Points = new Dictionary<string, int>(a.Points, StringComparer.OrdinalIgnoreCase);
                        if (a.Format < 1) a.Upgrade();
                        a.UseRtty();
                        return a;
                    }
                }
            }
            catch
            {
                // unlesbare Datei nicht still überschreiben: zur Fehlersuche daneben aufheben
                try { File.Copy(path, path + ".fehler", true); } catch { }
            }
            return WwaJan2027();
        }

        /// <summary>Eine aus CWKey kopierte Aktion (Betriebsart CW) auf RTTY umstellen; eigene Diplomstufen bleiben.</summary>
        public void UseRtty()
        {
            if (Modes.Contains("RTTY", StringComparer.OrdinalIgnoreCase)) return;
            Modes = new() { "RTTY" };
            if (Levels.SequenceEqual(new[] { 500, 2000, 4000 })) Levels = new AwardAction().Levels;
        }

        /// <summary>
        /// Alte WWA-Liste der ersten Testversion: Platzhalter (HI?WWA, II?WWA, SN?WWA) durch die einzelnen Rufzeichen
        /// der Teamseite ersetzen; selbst ergänzte Einträge bleiben.
        /// </summary>
        public void Upgrade()
        {
            if (Name.StartsWith("WWA", StringComparison.OrdinalIgnoreCase))
            {
                // alte WWA-Liste: durch die vollständige Liste der Teamseite ersetzen, selbst ergänzte Rufzeichen bleiben
                var list = WwaJan2027().Stations;
                foreach (var st in Stations)
                {
                    if (st.Call.Contains('?') || st.Call.Contains('*')) continue;
                    if (!list.Any(x => string.Equals(x.Call, st.Call, StringComparison.OrdinalIgnoreCase))) list.Add(st);
                }
                Stations = list;
            }
            Format = 1;
            Changed();
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(this, Json), new UTF8Encoding(false));
        }

        /// <summary>Liste als Text, eine Station je Zeile: „DA0WWA  Deutschland“.</summary>
        public string ListText() => string.Join("\n", Stations.Select(s => (s.Call + "  " + s.Country).Trim()));

        /// <summary>Text (eine Station je Zeile) als neue Liste übernehmen.</summary>
        public void SetListText(string text)
        {
            var list = new List<AwardStation>();
            foreach (var raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                int sp = line.IndexOfAny(new[] { ' ', '\t', ';', ',' });
                string call = (sp < 0 ? line : line[..sp]).Trim().ToUpperInvariant();
                string country = sp < 0 ? "" : line[(sp + 1)..].Trim(' ', '\t', ';', ',', '-', '–');
                if (call.Length > 0 && !list.Any(x => x.Call == call)) list.Add(new AwardStation { Call = call, Country = country });
            }
            Stations = list;
            Changed();
        }

        private static readonly Regex CallToken = new(@"^(?=[A-Z0-9]*\d)(?=[A-Z0-9]*[A-Z])[A-Z0-9]{3,8}$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Von der Teamseite kopierten Text einlesen: Rufzeichen erkennen, das Land ist die letzte Zeile ohne Rufzeichen davor.
        /// Neue Rufzeichen werden ergänzt, vorhandene bleiben. Rückgabe: Anzahl neuer Stationen.
        /// </summary>
        public int MergePasted(string text)
        {
            int added = 0;
            string country = "";
            foreach (var raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                var tokens = Regex.Split(line.ToUpperInvariant(), @"[\s,;:|/()]+").Where(t => t.Length > 0).ToList();
                var calls = tokens.Where(t => CallToken.IsMatch(t)).ToList();
                if (calls.Count == 0)
                {
                    // eine reine Textzeile ist ein Land (kurze Zeilen; lange Sätze überspringen)
                    if (line.Length <= 40 && !line.Any(char.IsDigit)) country = line;
                    continue;
                }
                // Zeile mit Land davor, z. B. „Germany: DA0WWA“
                string lineCountry = country;
                int colon = line.IndexOf(':');
                if (colon > 0 && !line[..colon].Any(char.IsDigit)) lineCountry = line[..colon].Trim(' ', '*', '-');
                foreach (var c in calls)
                {
                    if (Stations.Any(s => string.Equals(s.Call, c, StringComparison.OrdinalIgnoreCase))) continue;
                    Stations.Add(new AwardStation { Call = c, Country = lineCountry });
                    added++;
                }
            }
            Changed();
            return added;
        }

        /// <summary>Vorbelegung: Stationen der WWA-Teamseite (Stand 21.12.2026, nur Stationsrufzeichen, jedes einzeln – keine Platzhalter).</summary>
        public static AwardAction WwaJan2027()
        {
            var a = new AwardAction { Format = 1 };
            a.SetListText(string.Join("\n", new[]
            {
                "3B8WWA Mauritius",
                "4M5A Venezuela",
                "4M5DX Venezuela",
                "8A1WWA Indonesien",
                "9M2WWA West-Malaysia",
                "9M4WWA West-Malaysia",
                "9M8WWA Ost-Malaysia",
                "A43WWA Oman",
                "BA3RA China",
                "BA4OP China",
                "BA7CK China",
                "BH9CA China",
                "BI4SSB China",
                "BY0AB China",
                "BY1RX China",
                "BY2AA China",
                "BY4DX China",
                "BY5EA China",
                "BY6SX China",
                "BY8GA China",
                "CB4WWA Chile",
                "CV1WWA Uruguay",
                "DA0WWA Deutschland",
                "DU0WWA Philippinen",
                "E2WWA Thailand",
                "EG2WWA Spanien",
                "EG3WWA Spanien",
                "EG5WWA Spanien",
                "EG6WWA Balearen",
                "EG7WWA Spanien",
                "EG8WWA Kanarische Inseln",
                "EM0WWA Ukraine",
                "FR4KM Réunion",
                "GB2WWA England",
                "GB4WWA Schottland",
                "GB6WWA Wales",
                "GB8WWA Nordirland",
                "GB9WWA Jersey",
                "HB9WWA Schweiz",
                "HI0WWA Dominikanische Republik",
                "HI3WWA Dominikanische Republik",
                "HI4WWA Dominikanische Republik",
                "HI5WWA Dominikanische Republik",
                "HI6WWA Dominikanische Republik",
                "HI7WWA Dominikanische Republik",
                "HI8WWA Dominikanische Republik",
                "HI9WWA Dominikanische Republik",
                "II0WWA Italien",
                "II1WWA Italien",
                "II2WWA Italien",
                "II3WWA Italien",
                "II4WWA Italien",
                "II5WWA Italien",
                "II6WWA Italien",
                "II7WWA Italien",
                "II8WWA Italien",
                "II9WWA Sizilien",
                "IR0WWA Italien",
                "IR1WWA Italien",
                "IR3WWA Italien",
                "KP4WWA Puerto Rico",
                "LA1WWA Norwegen",
                "LZ0WWA Bulgarien",
                "N1W USA",
                "N4W USA",
                "N7W USA",
                "N8W USA",
                "N9W USA",
                "OH5WWA Finnland",
                "OL7WWA Tschechien",
                "OP0WWA Belgien",
                "OP5WWA Belgien",
                "PA6WWA Niederlande",
                "PD27WWA Niederlande",
                "PF27WWA Niederlande",
                "RW1F Europäisches Russland",
                "SB9WWA Schweden",
                "SC9WWA Schweden",
                "SK3WWA Schweden",
                "SN0WWA Polen",
                "SN1WWA Polen",
                "SN2WWA Polen",
                "SN3WWA Polen",
                "SN4WWA Polen",
                "SN5WWA Polen",
                "SN6WWA Polen",
                "SN7WWA Polen",
                "SX27W Griechenland",
                "TM1WWA Frankreich",
                "TM5WWA Frankreich",
                "TM9WWA Frankreich",
                "UP7WWA Kasachstan",
                "VE6WWA Kanada",
                "VE9WWA Kanada",
                "YO0WWA Rumänien",
                "YT5WWA Serbien",
            }));
            return a;
        }
    }
}
