// RTTY · FT-991A Edition · DA6NEL
// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace Rtty.Decoding
{
    /// <summary>Die drei Decoder aus IonoTTY.</summary>
    public enum DecoderId
    {
        /// <summary>A: ML, entscheidet je Ton nach Rauschabstand (stark bei Rauschen, QRM, langsamem Fading).</summary>
        A = 0,
        /// <summary>B: ATC + Bayes, Zeichentakt über alle wahrscheinlichen Lagen gemittelt (stark bei Flattern, Mehrweg).</summary>
        B = 1,
        /// <summary>C: DeepRTTY, neuronales Netz von e04 (stark bei schwachen Signalen; nur 45,45 Bd/170 Hz, verzögert).</summary>
        C = 2,
    }

    /// <summary>Ein Zeichen eines Decoders, mit Sicherheit und Zeit (Sekunden Audio seit dem Start).</summary>
    public sealed record DecodedChar(char C, byte Code, bool Fig, byte Conf, float[] Llr, double T, DecoderId Source)
    {
        /// <summary>Sicherheit 0…1.</summary>
        public double Confidence => Conf / 255.0;

        /// <summary>
        /// Das Zeichen in der anderen Umschaltung (Buchstaben ↔ Ziffern), 0 wenn es keines gibt.
        /// </summary>
        public char Other => Ita2.Decode(Code, !Fig);
    }

    /// <summary>ITA2 (Baudot) wie in IonoTTY: Buchstaben- und Ziffernreihe, US-TTY-Belegung.</summary>
    public static class Ita2
    {
        // Index = 5-Bit-Code; 0 = nichts/Steuerzeichen (LTRS 31, FIGS 27)
        private static readonly string Ltrs = new string(new[]
        {
            '\0', 'E', '\n', 'A', ' ', 'S', 'I', 'U', '\r', 'D', 'R', 'J', 'N', 'F', 'C', 'K',
            'T', 'Z', 'L', 'W', 'H', 'Y', 'P', 'Q', 'O', 'B', 'G', '\0', 'M', 'X', 'V', '\0',
        });
        private static readonly string Figs = new string(new[]
        {
            '\0', '3', '\n', '-', ' ', '\a', '8', '7', '\r', '$', '4', '\'', ',', '!', ':', '(',
            '5', '"', ')', '2', '#', '6', '0', '1', '9', '?', '&', '\0', '.', '/', ';', '\0',
        });

        public static char Decode(int code, bool fig)
        {
            if (code < 0 || code > 31) return '\0';
            char c = (fig ? Figs : Ltrs)[code];
            // die Klingel (BEL) und ähnliches zeigen wir nicht
            return c < ' ' && c != '\r' && c != '\n' ? '\0' : c;
        }

        /// <summary>Code und Umschaltung eines Zeichens (-1, wenn es nicht in ITA2 vorkommt).</summary>
        public static (int code, bool fig) Encode(char c)
        {
            c = char.ToUpperInvariant(c);
            int i = Ltrs.IndexOf(c, 1);
            if (i > 0 && c != '\0') return (i, false);
            i = Figs.IndexOf(c, 1);
            if (i > 0 && c != '\0') return (i, true);
            return (-1, false);
        }

        /// <summary>Gehört das Zeichen zu beiden Reihen (Leerzeichen, CR, LF)?</summary>
        public static bool ShiftFree(char c) => c is ' ' or '\r' or '\n';
    }
}
