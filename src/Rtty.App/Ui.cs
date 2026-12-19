// RTTY · FT-991A Edition · DA6NEL — Farben, Schriften und Bausteine der Oberfläche (Entwurf Variante A)
// SPDX-License-Identifier: GPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Rtty.App
{
    public static partial class Ui
    {
        public static readonly Color Bg = Color.Parse("#0B0D12");
        public static readonly Color Panel = Color.Parse("#0F131A");
        public static readonly Color Border = Color.Parse("#262C38");
        public static readonly Color Border2 = Color.Parse("#2F3644");
        public static readonly Color Text = Color.Parse("#E6E8EC");
        public static readonly Color Dim = Color.Parse("#9AA3B2");
        public static readonly Color Faint = Color.Parse("#7C8596");
        public static readonly Color Ghost = Color.Parse("#1C222D");
        public static readonly Color Accent = Color.Parse("#8EC5FF");
        public static readonly Color AccentBorder = Color.Parse("#1E74D0");
        public static readonly Color AccentFill = Color.Parse("#13233A");
        public static readonly Color Primary = Color.Parse("#1565C0");
        public static readonly Color ButtonBg = Color.Parse("#1B2029");
        /// <summary>Mark: bernsteinfarben.</summary>
        public static readonly Color Mark = Color.Parse("#FFB042");
        /// <summary>Space: cyan.</summary>
        public static readonly Color Space = Color.Parse("#48D6FF");
        public static readonly Color Call = Color.Parse("#FFB74D");
        public static readonly Color Ok = Color.Parse("#6FDC8A");
        public static readonly Color OkFill = Color.Parse("#14351F");
        public static readonly Color Bad = Color.Parse("#FF9C9C");
        public static readonly Color BadFill = Color.Parse("#4A1E22");
        public static readonly Color Log = Color.Parse("#2A7A40");
        public static readonly Color Stop = Color.Parse("#B3363A");
        public static readonly Color OnAir = Color.Parse("#E5484D");

        public static IBrush B(Color c) => new SolidColorBrush(c);

        public static readonly FontFamily Mono = new("avares://RTTY-FT991A/Assets/Fonts#DA6NEL Mono");
        public static readonly FontFamily MonoLight = new("avares://RTTY-FT991A/Assets/Fonts#DA6NEL Mono Light");
        public static readonly FontFamily Sans = new("fonts:Inter#Inter, $Default");

        /// <summary>Kachel mit Rahmen wie im Entwurf.</summary>
        public static Border Card(Control child, Thickness? padding = null) => new()
        {
            Background = B(Panel),
            BorderBrush = B(Border),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = padding ?? new Thickness(12, 10),
            Child = child,
        };

        public static TextBlock Label(string text) => new()
        {
            Text = text,
            FontSize = 11,
            Foreground = B(Dim),
            LetterSpacing = 0.6,
        };

        public static TextBlock MonoText(string text, double size, bool bold = false, Color? color = null) => new()
        {
            Text = text,
            FontFamily = Mono,
            FontSize = size,
            FontWeight = bold ? FontWeight.Bold : FontWeight.Normal,
            Foreground = B(color ?? Text),
            VerticalAlignment = VerticalAlignment.Center,
        };

        /// <summary>Knopf wie im Entwurf; <paramref name="on"/> = blau gefüllt (Schalter an).</summary>
        public static Button Btn(string text, bool primary = false)
        {
            var b = new Button
            {
                Content = text,
                Height = 30,
                Padding = new Thickness(11, 0),
                FontSize = 12,
                FontWeight = FontWeight.SemiBold,
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            Style(b, primary ? ButtonStyle.Primary : ButtonStyle.Normal);
            return b;
        }

        public enum ButtonStyle { Normal, On, Primary, Log, Stop }

        public static void Style(Button b, ButtonStyle s)
        {
            (Color bg, Color br, Color fg) = s switch
            {
                ButtonStyle.On => (AccentFill, AccentBorder, Accent),
                ButtonStyle.Primary => (Primary, Primary, Colors.White),
                ButtonStyle.Log => (Log, Log, Colors.White),
                ButtonStyle.Stop => (Stop, Stop, Colors.White),
                _ => (ButtonBg, Border2, Text),
            };
            b.Background = B(bg);
            b.BorderBrush = B(br);
            b.Foreground = B(fg);
        }

        public static void Toggle(Button b, bool on) => Style(b, on ? ButtonStyle.On : ButtonStyle.Normal);

        public static TextBox Input(string text = "", string watermark = "", double size = 15) => new()
        {
            Text = text,
            Watermark = watermark,
            FontFamily = Mono,
            FontSize = size,
            Background = B(Panel),
            BorderBrush = B(Border2),
            Foreground = B(Text),
            CornerRadius = new CornerRadius(8),
            VerticalContentAlignment = VerticalAlignment.Center,
        };
    }
}
