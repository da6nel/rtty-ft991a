// QSO-Assistent (DA6NEL) — Anpassung an das RTTY-Programm: Farben, Schrift und Knopftexte (Gegenstück zu AssistLook in CWKey)
// SPDX-License-Identifier: GPL-3.0-or-later

global using Lang = Rtty.Lang;

using Avalonia.Controls;
using Avalonia.Media;
using Rtty.App;

namespace QsoAssist
{
    internal static class AssistLook
    {
        public static FontFamily Mono => Ui.Mono;
        public static readonly IBrush Text = Ui.B(Ui.Text), Muted = Ui.B(Ui.Dim), Label = Ui.B(Ui.Dim), Card = Ui.B(Ui.Panel), Line = Ui.B(Ui.Border),
            Field = Ui.B(Ui.Bg), FieldLine = Ui.B(Ui.Border2), Btn = Ui.B(Ui.Btn2), Accent = Ui.B(Ui.Amber), AccentText = Ui.B(Ui.AmberText),
            AccentHover = Ui.B(Ui.AmberHover), OnAccent = Ui.B(Ui.OnAmber), Good = Ui.B(Ui.Ok), BadFill = Ui.B(Ui.BadFill), Log = Ui.B(LogGlow);

        /// <summary>Grün der Erinnerung ans Loggen und des leuchtenden LOG QSO.</summary>
        public static Color LogGlow => Color.FromRgb(0x3F, 0xB6, 0x5A);

        /// <summary>Überschrift im Stil des Programms.</summary>
        public static TextBlock Title(TextBlock t) { t.FontSize = 11; t.LetterSpacing = 0.6; t.Foreground = Muted; return t; }
        /// <summary>Knopftext, der klein bleiben soll (Textlinks); in RTTY unverändert.</summary>
        public static object Plain(string text) => text;
    }
}
