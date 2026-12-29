// RTTY · FT-991A Edition · DA6NEL
// SPDX-License-Identifier: GPL-3.0-or-later

namespace Rtty
{
    /// <summary>
    /// Die Oberfläche ist deutsch. Aus CWKey übernommene Stellen rufen noch Lang.T(italienisch, englisch, deutsch) auf;
    /// hier gilt immer Deutsch (fehlt der deutsche Text: Englisch).
    /// </summary>
    public static class Lang
    {
        public static string T(string it, string en, string? de = null) => de ?? en;
        /// <summary>Mit französischem Text, wie im gemeinsamen QSO-Assistenten; auch hier gilt Deutsch.</summary>
        public static string T(string it, string en, string de, string fr) => de;

        /// <summary>Deutsche Zahlen (1.234,5) ohne Abhängigkeit von installierten Kulturen.</summary>
        public static readonly System.Globalization.NumberFormatInfo De = new()
        {
            NumberDecimalSeparator = ",", NumberGroupSeparator = ".",
        };
    }
}
