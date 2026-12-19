// RTTY · FT-991A Edition · DA6NEL — Kontextkorrektur (Stufe 1): Umschaltfehler, Rufzeichen, RST
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Rtty.Data;

namespace Rtty.Decoding
{
    /// <summary>Ein Zeichen, wie es im Textfenster steht.</summary>
    public sealed class ShownChar
    {
        public char C { get; init; }
        /// <summary>Was die Abstimmung gelesen hatte (bei einer Korrektur anders als <see cref="C"/>).</summary>
        public char Original { get; init; }
        public bool Uncertain { get; init; }
        public bool Corrected => C != Original;
        /// <summary>Teil eines Rufzeichens mit gültigem Präfix.</summary>
        public bool InCall { get; init; }
        /// <summary>Erklärung der Korrektur (Tooltip), sonst leer.</summary>
        public string Note { get; init; } = "";
        public VotedChar? Source { get; init; }
    }

    /// <summary>
    /// Prüft den abgestimmten Text wortweise. Korrigiert wird nur, was nach einem typischen RTTY-Fehler aussieht, und das
    /// Original bleibt erhalten (Tooltip im Textfenster):
    /// <list type="bullet">
    /// <item>Verlorenes LTRS: Ziffern-/Zeichensalat in einem Wort wird in Buchstaben zurückgelesen, wenn das ein Rufzeichen
    /// oder ein bekanntes Wort ergibt (z. B. „53'5“ → „TEST“).</item>
    /// <item>Verlorenes FIGS beim Rapport: „TOO“ nach UR/RST → „599“.</item>
    /// <item>Rufzeichen: unsichere Zeichen werden gegen die Alternativen der Abstimmung geprüft; ergibt eine davon ein
    /// Rufzeichen, das in dieser Sitzung schon sicher gelesen wurde oder im Logbuch steht, wird es übernommen.</item>
    /// <item>RST: unsichere Stelle in „5?9“/„59?“ → 599.</item>
    /// </list>
    /// </summary>
    public sealed class ContextCorrector
    {
        private readonly List<VotedChar> _word = new();
        private readonly Dictionary<string, int> _sessionCalls = new(StringComparer.Ordinal);
        private string _prevWord = "";

        public CtyDat? Cty { get; set; }
        /// <summary>Rufzeichen aus dem Logbuch (zählen wie sicher gelesene).</summary>
        public HashSet<string> KnownCalls { get; } = new(StringComparer.Ordinal);
        public bool Enabled { get; set; } = true;

        /// <summary>Wörter, die im RTTY-Betrieb ständig vorkommen.</summary>
        private static readonly HashSet<string> Words = new(StringComparer.Ordinal)
        {
            "CQ", "DE", "TEST", "TU", "UR", "RST", "NAME", "QTH", "ES", "HW", "BK", "K", "KN", "SK", "PSE", "AGN", "TNX", "TKS",
            "FB", "OM", "GM", "GA", "GE", "GN", "73", "599", "5NN", "QRZ", "QSL", "QSO", "QRL", "DX", "CONTEST", "RTTY", "FER",
            "CALL", "OP", "RIG", "ANT", "WX", "AND", "THE", "IS", "MY", "YOUR", "NR", "SRI", "QSB", "QRM", "QRN", "VY", "GL",
            "BEST", "HAM", "LOG", "LOTW", "EQSL", "BURO", "CFM", "MNI", "HR", "HER", "IN", "TO", "ON", "AT", "W", "HI", "OK",
            "THANKS", "GOOD", "LUCK", "DAY", "WWW", "COM", "DIGI", "ALL", "AGN?", "QRZ?", "HW?",
        };

        private static readonly Regex CallShape = new(@"^(?:[A-Z0-9]{1,4}/)?(?:[A-Z]{1,2}[0-9]|[0-9][A-Z]{1,2}[0-9]?|[A-Z][0-9][A-Z]?)[0-9]?[A-Z]{1,4}(?:/[A-Z0-9]{1,4})?$", RegexOptions.Compiled);
        private const string LikelyFigs = "0123456789/?.-";   // „-“: Contest-Austausch wie 599-14-14
        private const string QwertyDigits = "QWERTYUIOP";

        /// <summary>Ein Zeichen der Abstimmung hinein; was fertig ist (ganze Wörter), heraus.</summary>
        public List<ShownChar> Feed(VotedChar v)
        {
            if (!Ita2.ShiftFree(v.C)) { _word.Add(v); return new List<ShownChar>(); }
            var o = FlushWord();
            o.Add(new ShownChar { C = v.C, Original = v.C, Source = v });
            return o;
        }

        /// <summary>Das angefangene Wort ausgeben (z. B. wenn länger nichts kommt).</summary>
        public List<ShownChar> FlushWord()
        {
            var o = Correct(_word);
            _word.Clear();
            return o;
        }

        /// <summary>Für die Testbank: alles auf einmal.</summary>
        public string CorrectAll(IEnumerable<VotedChar> chars)
        {
            var sb = new StringBuilder();
            foreach (var v in chars) foreach (var s in Feed(v)) sb.Append(s.C);
            foreach (var s in FlushWord()) sb.Append(s.C);
            return sb.ToString();
        }

        public bool IsCall(string w)
        {
            if (w.Length < 3 || w.Length > 13 || !CallShape.IsMatch(w)) return false;
            if (Cty == null) return true;
            return Cty.Check(w).Valid;
        }

        public IReadOnlyDictionary<string, int> SessionCalls => _sessionCalls;

        /// <summary>Erkannte Rufzeichen vergessen (Knopf „Leeren“, nach dem Loggen).</summary>
        public void ClearSession() => _sessionCalls.Clear();

        private List<ShownChar> Correct(List<VotedChar> w)
        {
            var res = new List<ShownChar>();
            if (w.Count == 0) return res;
            string orig = new string(w.Select(c => c.C).ToArray());
            string text = orig;
            string note = "";
            if (Enabled)
            {
                if (FixLostLtrs(w, out var t1)) { text = t1; note = "Umschaltung verloren: als Buchstaben gelesen"; }
                else if (FixLostFigsRst(orig, out var t2)) { text = t2; note = "Umschaltung verloren: Rapport als Ziffern gelesen"; }
                else if (FixCall(w, out var t3)) { text = t3; note = "Rufzeichen mit unsicherem Zeichen, bekannt aus dieser Sitzung/dem Logbuch"; }
                else if (FixRst(w, out var t4)) { text = t4; note = "Rapport mit unsicherem Zeichen"; }
            }
            bool call = IsCall(text);
            if (call && text == orig && w.All(c => !c.Uncertain))
                _sessionCalls[text] = _sessionCalls.GetValueOrDefault(text) + 1;
            for (int i = 0; i < w.Count; i++)
            {
                char c = i < text.Length ? text[i] : w[i].C;
                res.Add(new ShownChar
                {
                    C = c,
                    Original = w[i].C,
                    Uncertain = w[i].Uncertain && c == w[i].C,
                    InCall = call,
                    Note = c != w[i].C ? note + $" (gelesen: {orig})" : "",
                    Source = w[i],
                });
            }
            _prevWord = text;
            return res;
        }

        // ---- verlorenes LTRS: Ziffernreihe in Buchstaben zurücklesen

        private bool FixLostLtrs(List<VotedChar> w, out string text)
        {
            text = "";
            // die erste Stelle, ab der das Wort in der Ziffernreihe steht
            int start = -1;
            for (int i = 0; i < w.Count; i++) if (w[i].Fig) { start = i; break; }
            if (start < 0) return false;
            if (w.Skip(start).Any(c => !c.Fig)) return false;              // mitten im Wort zurück auf Buchstaben: echt
            string figs = new string(w.Skip(start).Select(c => c.C).ToArray());
            if (figs.All(c => LikelyFigs.IndexOf(c) >= 0)) return false;   // Ziffern, „/“, „?“, „-“: echt
            int nd = figs.Count(char.IsDigit);
            if (nd >= 3 && nd * 2 >= figs.Length) return false;          // überwiegend Ziffern: echt (z. B. 599-14-1( )
            string head = new string(w.Take(start).Select(c => c.C).ToArray());
            var candidates = new List<string>();
            // a) alles ab start war Buchstaben; b) die Ziffern am Anfang waren echt (Rufzeichen „DL1“ + verlorenes LTRS)
            candidates.Add(head + Letters(w.Skip(start)));
            int digits = 0;
            while (start + digits < w.Count && char.IsDigit(w[start + digits].C)) digits++;
            if (digits > 0 && digits < w.Count - start)
                candidates.Add(head + new string(w.Skip(start).Take(digits).Select(c => c.C).ToArray()) + Letters(w.Skip(start + digits)));
            string best = "";
            int bestScore = 0;
            foreach (var c in candidates)
            {
                if (c.Contains('\0')) continue;
                int s = Plausible(c);
                if (s > bestScore) { bestScore = s; best = c; }
            }
            if (bestScore < 2) return false;
            text = best;
            return true;
        }

        private static string Letters(IEnumerable<VotedChar> cs) => new string(cs.Select(c => Ita2.Decode(c.Code, false)).ToArray());

        /// <summary>Wie plausibel ein Wort ist: 3 bekanntes Wort/Rufzeichen, 2 mit Vokal und ohne Satzzeichen, sonst 0.</summary>
        private int Plausible(string w)
        {
            if (Words.Contains(w) || KnownCalls.Contains(w) || _sessionCalls.ContainsKey(w)) return 4;
            if (IsCall(w)) return 3;
            // ein kurzes Wort mit Vokal; lange Buchstabenketten sind eher Zufall
            if (w.Length is >= 2 and <= 6 && w.All(char.IsLetter) && w.Any(c => "AEIOUY".IndexOf(c) >= 0)) return 2;
            return 0;
        }

        // ---- verlorenes FIGS beim Rapport

        private bool FixLostFigsRst(string w, out string text)
        {
            text = "";
            if (w.Length != 3 || !w.All(c => QwertyDigits.IndexOf(c) >= 0)) return false;
            string d = new string(w.Select(c => "1234567890"[QwertyDigits.IndexOf(c)]).ToArray());
            if (!Regex.IsMatch(d, "^[1-5][1-9][1-9]$")) return false;
            if (_prevWord is not ("UR" or "RST" or "599" or "5NN" or "ES") && d != "599") return false;
            if (Words.Contains(w) && _prevWord is not ("UR" or "RST")) return false;
            text = d;
            return true;
        }

        // ---- Rufzeichen mit unsicherem Zeichen

        private bool FixCall(List<VotedChar> w, out string text)
        {
            text = "";
            if (w.Count < 3 || !w.Any(c => c.Uncertain)) return false;
            string orig = new string(w.Select(c => c.C).ToArray());
            if (Known(orig)) return false;
            // jede unsichere Stelle gegen ihre Alternativen (höchstens zwei Stellen)
            var idx = Enumerable.Range(0, w.Count).Where(i => w[i].Uncertain && w[i].Alternatives.Length > 0).Take(2).ToList();
            if (idx.Count == 0) return false;
            var found = new List<string>();
            void Try(char[] cur, int k)
            {
                if (k == idx.Count)
                {
                    string s = new string(cur);
                    if (s != orig && Known(s)) found.Add(s);
                    return;
                }
                int i = idx[k];
                Try(cur, k + 1);
                char keep = cur[i];
                foreach (char a in w[i].Alternatives) { cur[i] = a; Try(cur, k + 1); }
                cur[i] = keep;
            }
            Try(orig.ToCharArray(), 0);
            found = found.Distinct().ToList();
            if (found.Count != 1) return false;   // nicht eindeutig: lieber nichts ändern
            text = found[0];
            return true;
        }

        private bool Known(string w) => KnownCalls.Contains(w) || _sessionCalls.GetValueOrDefault(w) >= 2;

        // ---- RST mit unsicherem Zeichen

        private static bool FixRst(List<VotedChar> w, out string text)
        {
            text = "";
            if (w.Count != 3) return false;
            string s = new string(w.Select(c => c.C).ToArray());
            if (s == "599" || !w.Any(c => c.Uncertain)) return false;
            var c = s.ToCharArray();
            for (int i = 0; i < 3; i++)
                if (w[i].Uncertain && w[i].Alternatives.Contains("599"[i])) c[i] = "599"[i];
            string t = new string(c);
            if (t != "599") return false;
            text = t;
            return true;
        }
    }
}
