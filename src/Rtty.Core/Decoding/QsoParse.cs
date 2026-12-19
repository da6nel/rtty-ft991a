// RTTY · FT-991A Edition · DA6NEL — Austausch, RST, Name und QTH aus dem dekodierten Text lesen (wie der QSO-Assistent in CWKey)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Rtty.Decoding
{
    public static class QsoParse
    {
        private static readonly HashSet<string> Filler = new(StringComparer.Ordinal)
        {
            "TU", "DE", "K", "KN", "BK", "QRZ", "CQ", "TEST", "AGN", "NR", "R", "RR", "OK", "73", "GL", "TNX", "TKS", "UR", "RST", "ES", "FB", "QSL", "PSE", "HW", "SK", "EE", "CFM",
        };

        private static readonly Regex Rst = new(@"^(5[1-9][1-9]|5NN|5N9|59N)$", RegexOptions.Compiled);
        private static readonly Regex Word = new(@"[A-Z0-9/]+", RegexOptions.Compiled);
        private static readonly Regex CallLike = new(@"^(?=.*\d)(?=.*[A-Z])[A-Z0-9/]{3,}$", RegexOptions.Compiled);

        /// <summary>
        /// Contest-Austausch nach dem eigenen Rufzeichen, z. B. „DA6NEL 599 14 14“ → „14“, „DA6NEL 599 001 1234 001 1234“
        /// (2 Teile) → „001 1234“. RST und Füllwörter fallen weg; null, solange nicht alle <paramref name="fields"/> Teile da sind.
        /// </summary>
        public static string? Exchange(string text, string myCall, int fields)
        {
            var words = Words(text);
            int at = LastIndexOfCall(words, myCall);
            if (at < 0) return null;
            var parts = new List<string>();
            foreach (var w in words.Skip(at + 1))
            {
                if (IsCall(w, myCall)) { if (parts.Count > 0) break; continue; }
                if (Rst.IsMatch(w) || Filler.Contains(w)) continue;
                if (w.Length > 6) continue;
                parts.Add(w);
                if (parts.Count >= Math.Clamp(fields, 1, 3)) return string.Join(' ', parts);
            }
            return null;
        }

        /// <summary>Gegebene RST, Name und QTH aus einem normalen QSO („UR RST 579 579 NAME PETER QTH DRESDEN“).</summary>
        public static (string? Rst, string? Name, string? Qth) Ragchew(string text)
        {
            var w = Words(text);
            string? rst = null, name = null, qth = null;
            for (int i = 0; i < w.Count - 1; i++)
            {
                string a = w[i], b = w[i + 1];
                if ((a == "RST" || a == "UR") && Rst.IsMatch(b)) rst = b;
                else if ((a == "NAME" || a == "OP") && b != "IS" && b.All(char.IsLetter) && b.Length >= 2) name = b;
                else if (a == "NAME" && b == "IS" && i + 2 < w.Count && w[i + 2].All(char.IsLetter)) name = w[i + 2];
                else if (a == "QTH" && b != "IS" && b.All(char.IsLetter) && b.Length >= 2) qth = b;
                else if (a == "QTH" && b == "IS" && i + 2 < w.Count && w[i + 2].All(char.IsLetter)) qth = w[i + 2];
            }
            return (rst, name, qth);
        }

        private static List<string> Words(string text) => Word.Matches(text.ToUpperInvariant()).Select(m => m.Value).ToList();

        private static int LastIndexOfCall(List<string> words, string myCall)
        {
            string my = myCall.Trim().ToUpperInvariant();
            if (my.Length < 3) return -1;
            for (int i = words.Count - 1; i >= 0; i--) if (words[i] == my) return i;
            return -1;
        }

        private static bool IsCall(string w, string myCall) =>
            w == myCall.ToUpperInvariant() || (w.Length >= 4 && CallLike.IsMatch(w) && !w.All(char.IsDigit) && !Regex.IsMatch(w, @"^\d+[A-Z]{1,2}$"));
    }
}
