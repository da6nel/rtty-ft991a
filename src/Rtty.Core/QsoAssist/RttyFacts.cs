// RTTY · FT-991A Edition · DA6NEL — was der gemeinsame QSO-Assistent (QsoFacts, aus CWKey) für RTTY anders braucht
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Text.RegularExpressions;

namespace QsoAssist
{
    public static class RttyFacts
    {
        // Rapport, auch in der Buchstabenlage gelesen (verlorenes Umschaltzeichen): T=5 O=9 I=8 U=7 Y=6 R=4 E=3, also TOO = 599
        private static readonly Regex Report = new(@"^[345ERT][6789YUIO][9O]$", RegexOptions.Compiled);
        private static readonly Regex Token = new(@"[A-Z0-9/]+|[^A-Z0-9/]+", RegexOptions.Compiled);

        /// <summary>
        /// Dekodierten Text für <see cref="QsoFacts"/> vorbereiten: Ein Zeilenende trennt Angaben wie in CW das «=», und ein in der
        /// falschen Lage gelesener Rapport hinter RST/UR sowie «73» werden zurückübersetzt.
        /// </summary>
        public static string Prepare(string? text)
        {
            string t = (text ?? "").ToUpperInvariant().Replace("\r", "").Replace("\n", " = ");
            var sb = new System.Text.StringBuilder(t.Length);
            bool after = false;
            foreach (Match m in Token.Matches(t))
            {
                string w = m.Value;
                if (!char.IsAsciiLetterOrDigit(w[0]) && w[0] != '/') { if (w.Contains('=')) after = false; sb.Append(w); continue; }
                if (w is "RST" or "UR" or "RPRT" or "RPT" or "SIG" or "SIGS") after = true;
                else if (after && w is "IS" or "HR") { }
                else if (after && Report.IsMatch(w)) w = Figures(w);
                else after = false;
                if (w == "UE") w = "73";
                sb.Append(w);
            }
            return sb.ToString();
        }

        private static string Figures(string s) => string.Create(s.Length, s, static (d, x) =>
        {
            const string letters = "QWERTYUIOP";
            for (int i = 0; i < d.Length; i++) { int k = letters.IndexOf(x[i]); d[i] = k < 0 ? x[i] : (char)('0' + (k + 1) % 10); }
        });

        /// <summary>
        /// Text ab der letzten Stelle, an der sich <paramref name="call"/> gemeldet hat («DE DL1ABC», sonst das Rufzeichen selbst);
        /// leer, wenn es nicht vorkommt. So landen Name und QTH der vorigen Station nicht bei der neuen.
        /// </summary>
        public static string Since(string text, string call)
        {
            if (string.IsNullOrEmpty(call)) return "";
            int i = text.LastIndexOf("DE " + call, StringComparison.OrdinalIgnoreCase);
            if (i < 0) i = text.LastIndexOf(call, StringComparison.OrdinalIgnoreCase);
            return i < 0 ? "" : text[i..];
        }

        /// <summary>
        /// Vorschlag für den eigenen Rapport. S-Stufe aus dem S-Meter (S9 = −73 dBm, 6 dB je Stufe). Die Lesbarkeit richtet sich nach dem
        /// Rauschabstand des schwächeren Tons, so wie ihn der Decoder misst: ab 12 dB liest er praktisch fehlerfrei, bei 10 dB mit
        /// etwa 8 % und bei 8 dB mit über 25 % Fehlern (gemessen mit künstlichem Rauschen). Darunter kein Vorschlag.
        /// </summary>
        public static (string Rst, int S)? SuggestRst(double dbm, double snrDb)
        {
            if (double.IsNaN(dbm) || double.IsNaN(snrDb) || snrDb < 8) return null;
            int s = Math.Clamp((int)Math.Round((dbm + 127) / 6.0), 1, 9);
            int r = snrDb >= 12 ? 5 : snrDb >= 10 ? 4 : 3;
            return ($"{r}{s}9", s);
        }
    }
}
