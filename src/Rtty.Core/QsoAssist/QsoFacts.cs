// QSO-Assistent (DA6NEL) — was die Gegenstation gegeben hat: Rapport, Name, QTH, Locator und das Ende des QSOs
// SPDX-License-Identifier: GPL-3.0-or-later
//
// Gemeinsamer Baustein für CWKey und das RTTY-Programm (rtty-ft991a). Diese Datei kennt weder CW noch RTTY und braucht
// nichts aus dem übrigen Programm: Sie bekommt nur Text und Messwerte. Beim Übernehmen unverändert kopieren.

using System;
using System.Collections.Generic;
using System.Linq;

namespace QsoAssist
{
    /// <summary>Ein Wert aus dem Text und wie oft er gleich gehört wurde.</summary>
    public readonly record struct Heard(string Value, int Count);

    /// <summary>
    /// Liest den mitgeschriebenen Text. Kam etwas mehrfach und einmal davon falsch, gewinnt, was am häufigsten gleich war;
    /// bei Gleichstand die letzte Angabe.
    /// </summary>
    public static class QsoFacts
    {
        private static readonly HashSet<string> Stop = new(StringComparer.Ordinal)
        {
            "=", "BT", "AR", "SK", "K", "KN", "BK", "DE", "ES", "HW", "HR", "IS", "NAME", "NM", "OP", "OPR", "QTH", "QRA", "LOC", "LOCATOR", "GRID", "WWL",
            "RST", "UR", "RPRT", "RPT", "SIG", "SIGS", "TNX", "TKS", "TU", "FER", "FB", "OM", "DR", "MY", "NR", "IN", "NEAR", "WX", "RIG", "ANT", "PWR", "TEMP",
            "QSL", "QRZ", "CQ", "PSE", "AGN", "GL", "GM", "GA", "GE", "GD", "GB", "HPE", "CUAGN", "CU", "SO", "AND", "THE", "HERE", "R", "RR", "DOK", "AGE", "CFM",
        };
        // Ortsnamen aus mehreren Wörtern, auch wenn sie nur einmal gegeben werden
        private static readonly HashSet<string> TownStart = new(StringComparer.Ordinal)
        {
            "BAD", "SANKT", "ST", "SAINT", "SAN", "SANTA", "SANTO", "SAO", "NEW", "LOS", "LAS", "LA", "LE", "LES", "EL", "DEN", "PORT", "FORT", "MOUNT", "MT", "NORTH",
            "SOUTH", "EAST", "WEST", "VILA", "VILLA", "RIO", "MONTE", "CASTEL", "GROSS", "KLEIN", "ALT", "NEU", "OBER", "UNTER", "MARKT", "STARA", "STARY", "NOVA", "NOVY", "NOWY", "NOWA",
        };

        /// <summary>Rapport: «UR RST 579 579», «UR 5NN», «UR SIGS 579», «RST 5 7 9». N und T stehen für 9 und 0.</summary>
        public static Heard? Rst(string? text)
        {
            var w = Words(text);
            var v = new Votes();
            for (int i = 0; i < w.Count; i++)
            {
                if (w[i] is not ("RST" or "UR" or "RPRT" or "RPT" or "SIG" or "SIGS")) continue;
                int j = i + 1;
                while (j < w.Count && w[j] is "RST" or "UR" or "RPRT" or "RPT" or "SIG" or "SIGS" or "IS" or "HR") j++;
                v.Group();
                while (j < w.Count && Report(w, ref j) is { } r) v.Add(r);
                i = Math.Max(i, j - 1);
            }
            return v.Best();
        }

        /// <summary>Ein Rapport ab Wort <paramref name="j"/>, auch in einzelnen Ziffern («5 7 9»); null, wenn dort keiner steht.</summary>
        private static string? Report(List<string> w, ref int j)
        {
            string s = "";
            int k = j;
            while (k < w.Count && s.Length < 3 && w[k].Length <= 3 - s.Length) s += w[k++];
            if (s.Length != 3 || s[0] is < '1' or > '5' || !Num(s[1], false) || !Num(s[2], true)) return null;
            j = k;
            return s.Replace('N', '9').Replace('T', '0');
            static bool Num(char c, bool _) => c is >= '1' and <= '9' or 'N' or 'T';
        }

        /// <summary>Name: «NAME PETER PETER», «OP HANS», «MY NAME IS ANNA», «NAME HR IS ANNA». Eigene Angaben nie.</summary>
        public static Heard? Name(string? text, IEnumerable<string>? own = null)
        {
            var mine = OwnWords(own);
            var w = Words(text);
            var v = new Votes();
            for (int i = 0; i < w.Count; i++)
            {
                if (w[i] is not ("NAME" or "NM" or "OP" or "OPR")) continue;
                int j = i + 1;
                while (j < w.Count && w[j] is "HR" or "IS" or "HERE") j++;
                if (j >= w.Count || !IsWord(w[j], 12) || Stop.Contains(w[j]) || IsOwn(w[j], mine)) continue;
                v.Group();
                string first = w[j];
                while (j < w.Count && IsWord(w[j], 12) && (w[j] == first || Near(w[j], first))) v.Add(w[j++]);
            }
            return v.Best();
        }

        /// <summary>
        /// QTH: «QTH DRESDEN», «QTH NR HALLE», «QTH BAD ELSTER BAD ELSTER», «QTH IS BRAND ERBISDORF =». Eigene Angaben nie, auch nicht
        /// mit einem falsch gelesenen Zeichen: Die eigene Sendung, die der Decoder mitliest, ist nicht die Angabe der Gegenstation.
        /// </summary>
        public static Heard? Qth(string? text, IEnumerable<string>? own = null)
        {
            var mine = OwnWords(own);
            var w = Words(text);
            var v = new Votes();
            for (int i = 0; i < w.Count; i++)
            {
                if (w[i] != "QTH") continue;
                int j = i + 1;
                while (j < w.Count && w[j] is "HR" or "IS" or "NR" or "IN" or "NEAR" or "HERE") j++;
                var run = new List<string>();
                while (j < w.Count && run.Count < 9 && IsWord(w[j], 20) && !Stop.Contains(w[j])) run.Add(w[j++]);
                if (run.Count == 0 || IsOwn(run[0], mine)) continue;
                bool closed = j < w.Count && w[j] is "=" or "BT";
                int p = Period(run);
                v.Group();
                if (p > 0)
                    for (int k = 0; k + p <= run.Count && Same(run, 0, k, p); k += p) v.Add(string.Join(' ', run.GetRange(k, p)));
                else
                    v.Add(string.Join(' ', run.Take(run.Count == 1 ? 1 : TownStart.Contains(run[0]) || (closed && run.Count == 2) ? 2 : 1)));
            }
            return v.Best();
        }

        /// <summary>Kürzeste Wortfolge (1–3 Wörter), die sofort wiederholt wird; 0, wenn sich nichts wiederholt.</summary>
        private static int Period(List<string> run)
        {
            for (int p = 1; p <= 3 && 2 * p <= run.Count; p++) if (Same(run, 0, p, p)) return p;
            return 0;
        }

        private static bool Same(List<string> r, int a, int b, int n)
        {
            for (int i = 0; i < n; i++) if (r[a + i] != r[b + i] && !(r[a + i].Length >= 4 && Near(r[a + i], r[b + i]))) return false;
            return true;
        }

        /// <summary>Locator: «LOC JO61UB», «GRID JO61», «LOC JO 61 UB», «QTH JO61UB»; sechsstellig auch ohne Stichwort. Der eigene nie.</summary>
        public static Heard? Locator(string? text, string? own = null)
        {
            string me = (own ?? "").Trim().ToUpperInvariant();
            var w = Words(text);
            var v = new Votes();
            for (int i = 0; i < w.Count; i++)
            {
                bool key = w[i] is "LOC" or "LOCATOR" or "GRID" or "QRA" or "WWL" or "QTH";
                int j = i;
                if (key) { j++; while (j < w.Count && w[j] is "HR" or "IS" or "LOC" or "GRID") j++; }
                else if (w[i].Length != 6) continue;
                v.Group();
                while (j < w.Count)
                {
                    string s = w[j]; int k = j + 1;
                    if (key && s.Length == 2 && k < w.Count && IsGrid(s + w[k])) s += w[k++];
                    if (key && s.Length == 4 && IsGrid(s) && k < w.Count && w[k].Length == 2 && IsGrid(s + w[k])) s += w[k++];
                    if (!IsGrid(s) || (!key && s.Length != 6)) break;
                    if (me.Length < 4 || s != me[..Math.Min(me.Length, s.Length)]) v.Add(s);
                    j = k;
                }
                i = Math.Max(i, j - 1);
            }
            // vierstellig gegeben und sechsstellig ergänzt: dasselbe Feld, die genauere Angabe zählt
            v.Merge((lang, kurz) => lang.Length == 6 && kurz.Length == 4 && lang.StartsWith(kurz, StringComparison.Ordinal));
            return v.Best();
        }

        /// <summary>Gültiger Locator mit 4 oder 6 Stellen.</summary>
        public static bool IsGrid(string? s) =>
            s is { Length: 4 or 6 } && s[0] is >= 'A' and <= 'R' && s[1] is >= 'A' and <= 'R' && char.IsAsciiDigit(s[2]) && char.IsAsciiDigit(s[3])
            && (s.Length == 4 || (s[4] is >= 'A' and <= 'X' && s[5] is >= 'A' and <= 'X'));

        /// <summary>Verabschiedung im Text: 73, 72 (QRP) oder SK als eigenes Wort.</summary>
        public static bool Goodbye(string? text) => Words(text).Any(x => x is "73" or "72" or "SK" or "73S" or "7373");

        /// <summary>
        /// Vorschlag für den eigenen Rapport: S-Stufe aus dem S-Meter (S9 = −73 dBm, 6 dB je Stufe), Lesbarkeit aus dem Rauschabstand,
        /// Ton immer 9. Null, wenn ein Messwert fehlt oder das Signal zu schwach zum Lesen ist.
        /// </summary>
        public static (string Rst, int S)? SuggestRst(double dbm, double snrDb)
        {
            if (double.IsNaN(dbm) || double.IsNaN(snrDb) || snrDb < 6) return null;
            int s = Math.Clamp((int)Math.Round((dbm + 127) / 6.0), 1, 9);
            int r = snrDb >= 12 ? 5 : snrDb >= 8 ? 4 : 3;
            return ($"{r}{s}9", s);
        }

        // ---------------------------------------------------------------- Helfer

        /// <summary>Stimmen je Wert; eine Gruppe ist eine zusammenhängende Angabe nach einem Stichwort.</summary>
        private sealed class Votes
        {
            private readonly List<(string v, int group, int n)> _l = new();
            private int _group;
            public void Group() => _group++;
            public void Add(string s)
            {
                int i = _l.FindIndex(x => x.v == s);
                if (i < 0) _l.Add((s, _group, 1));
                else _l[i] = (s, _group, _l[i].n + 1);
            }
            public void Merge(Func<string, string, bool> sameButShorter)
            {
                for (int a = 0; a < _l.Count; a++)
                    for (int b = _l.Count - 1; b >= 0; b--)
                        if (a < _l.Count && a != b && sameButShorter(_l[a].v, _l[b].v))
                        {
                            _l[a] = (_l[a].v, Math.Max(_l[a].group, _l[b].group), _l[a].n + _l[b].n);
                            _l.RemoveAt(b);
                            if (b < a) a--;
                        }
            }
            // meiste Stimmen; bei Gleichstand die letzte Angabe, darin das zuerst gegebene Wort
            public Heard? Best()
            {
                if (_l.Count == 0) return null;
                var m = _l[0];
                foreach (var x in _l) if (x.n > m.n || (x.n == m.n && x.group > m.group)) m = x;
                return new Heard(m.v, m.n);
            }
        }

        private static List<string> Words(string? text)
        {
            var l = new List<string>();
            var sb = new System.Text.StringBuilder();
            void Flush() { if (sb.Length > 0) { l.Add(sb.ToString()); sb.Clear(); } }
            foreach (char c in (text ?? "").ToUpperInvariant())
            {
                if (char.IsAsciiLetterOrDigit(c) || c == '/') { sb.Append(c); continue; }
                Flush();
                if (c == '=') l.Add("=");
            }
            Flush();
            return l;
        }

        private static bool IsWord(string s, int max) => s.Length >= 2 && s.Length <= max && s.All(char.IsAsciiLetter);

        /// <summary>Eigene Angaben in einzelne Wörter zerlegt («Brand-Erbisdorf» → BRAND, ERBISDORF).</summary>
        private static List<string> OwnWords(IEnumerable<string>? own) =>
            own == null ? new List<string>() : own.SelectMany(o => Words(o)).Where(x => x.Length >= 2).Distinct().ToList();

        /// <summary>Gleich einem eigenen Wort; ab 4 Buchstaben auch mit einem Zeichen Unterschied (DANIFL für DANIEL).</summary>
        private static bool IsOwn(string w, List<string> mine) => mine.Any(o => w == o || (o.Length >= 4 && w.Length >= 4 && Near(w, o)));

        /// <summary>Zwei Wörter, die sich in höchstens einem Zeichen unterscheiden (vertauscht, mehr oder weniger).</summary>
        public static bool Near(string a, string b)
        {
            if (Math.Abs(a.Length - b.Length) > 1) return false;
            int i = 0, j = 0, diff = 0;
            while (i < a.Length && j < b.Length)
            {
                if (a[i] == b[j]) { i++; j++; continue; }
                if (++diff > 1) return false;
                if (a.Length > b.Length) i++; else if (b.Length > a.Length) j++; else { i++; j++; }
            }
            return diff + (a.Length - i) + (b.Length - j) <= 1;
        }
    }
}
