// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Rtty.Decoding;

namespace Rtty.Tests
{
    internal static class H
    {
        /// <summary>Text als abgestimmte Zeichen; fig = Text wurde in Ziffernlage empfangen (Umschaltung verloren).</summary>
        public static List<VotedChar> Voted(string text, bool fig = false, string uncertain = "", string alternatives = "")
        {
            var o = new List<VotedChar>();
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                var (code, f) = Ita2.Encode(ch);
                char shown = ch;
                bool isFig = f;
                if (fig && !Ita2.ShiftFree(ch)) { shown = Ita2.Decode(code, true); isFig = true; }
                bool unc = i < uncertain.Length && uncertain[i] == '?';
                o.Add(new VotedChar
                {
                    C = shown, T = i * 0.165, Confidence = unc ? 0.3 : 0.95, Uncertain = unc,
                    Code = (byte)code, Fig = isFig, Alternatives = unc ? alternatives : "",
                });
            }
            return o;
        }

        public static DecodedChar D(char c, double t, DecoderId src, byte conf = 230)
        {
            var (code, fig) = Ita2.Encode(c);
            return new DecodedChar(c, (byte)code, fig, conf, new float[5], t, src);
        }

        public static List<DecodedChar> Stream(string text, double t0, DecoderId src, byte conf = 230, double cs = 7.5 / 45.45)
            => text.Select((c, i) => D(c, t0 + i * cs, src, conf)).ToList();
    }
}
