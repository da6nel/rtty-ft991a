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

        // Tasten wie in CWKey FT-991A Edition 0.9.9 (Nachtthema): Bernstein als Akzent, Frontplatten-Tasten mit LED-Strich
        public static readonly Color Amber = Color.FromRgb(0xF0, 0x8C, 0x2E);
        public static readonly Color AmberHover = Color.FromRgb(0xFF, 0xAE, 0x45);
        public static readonly Color AmberText = Color.FromRgb(0xFF, 0xB8, 0x5C);
        /// <summary>Schrift auf Bernstein-Flächen (dunkel, gut lesbar).</summary>
        public static readonly Color OnAmber = Color.FromRgb(0x1A, 0x12, 0x06);
        public static readonly Color Btn2 = Color.FromRgb(0x1B, 0x20, 0x29);
        public static readonly Color Btn2Hover = Color.FromRgb(0x24, 0x2B, 0x37);

        /// <summary>
        /// Frontplatten-Taste wie in CWKey 0.9.9 (Klasse „led“): DA6NEL Mono fett, Verlauf, LED-Strich oben, der leuchtet,
        /// wenn die Funktion an ist. <paramref name="primary"/> = Bernstein gefüllt (Hauptaktion, z. B. Speichern).
        /// </summary>
        public static Button Btn(string text, bool primary = false)
        {
            var b = new Button
            {
                Content = text,
                Padding = new Thickness(10, 9, 10, 4),
                FontSize = 12,
                MinHeight = 0,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            if (primary) Style(b, ButtonStyle.Primary);
            else { b.Classes.Add("led"); b.Foreground = B(Text); }
            return b;
        }

        /// <summary>Schlichter Knopf ohne LED wie „Trennen“ in CWKey (Fläche #1B2029, Rand #2F3644).</summary>
        public static Button Plain(string text) => new()
        {
            Content = text, Padding = new Thickness(10, 4), FontSize = 12, MinHeight = 0, CornerRadius = new CornerRadius(6),
            Background = B(Btn2), BorderBrush = B(Border2), BorderThickness = new Thickness(1), Foreground = B(Text),
            VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
        };

        /// <summary>Symboltaste mit LED (Logbuch, Einstellungen) wie oben rechts in CWKey.</summary>
        public static Button IconBtn(string icon) => new()
        {
            Content = Icon(icon, 14), Padding = new Thickness(8, 8, 8, 3), FontSize = 11, MinHeight = 0, CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center, Classes = { "led" },
        };

        public enum ButtonStyle { Normal, On, Primary, Log, Stop }

        public static void Style(Button b, ButtonStyle s)
        {
            switch (s)
            {
                case ButtonStyle.Primary:
                    b.Classes.Remove("led");
                    b.Background = B(Amber); b.BorderBrush = B(Amber); b.Foreground = B(OnAmber);
                    b.FontWeight = FontWeight.SemiBold;
                    break;
                case ButtonStyle.Log:
                case ButtonStyle.Stop:
                    if (!b.Classes.Contains("led")) b.Classes.Add("led");
                    b.Classes.Set("green", s == ButtonStyle.Log);
                    b.Classes.Set("red", s == ButtonStyle.Stop);
                    b.Foreground = B(s == ButtonStyle.Log ? LogText : StopText);
                    break;
                default:
                    if (b.Classes.Contains("led")) SetLed(b, s == ButtonStyle.On);
                    else
                    {
                        b.Background = B(s == ButtonStyle.On ? AccentFill : Btn2);
                        b.BorderBrush = B(s == ButtonStyle.On ? Amber : Border2);
                    }
                    break;
            }
        }

        /// <summary>Schalter an/aus: den Zustand zeigt allein der LED-Strich, die Schrift bleibt hell (wie CWKey).</summary>
        public static void Toggle(Button b, bool on) => Style(b, on ? ButtonStyle.On : ButtonStyle.Normal);

        /// <summary>Text in Farbe, Tastenkürzel als kleines dunkles Schild („LOG QSO  Strg ↵“), wie in CWKey.</summary>
        public static Control KeyLabel(string text, string key, Color fg)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 3, 0, 0) };
            p.Children.Add(new TextBlock { Text = text, Foreground = new SolidColorBrush(fg), VerticalAlignment = VerticalAlignment.Center });
            p.Children.Add(new Avalonia.Controls.Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x14, 0x19, 0x20)), BorderBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x41, 0x4D)), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 0), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = key, FontFamily = Mono, FontSize = 10, FontWeight = FontWeight.Normal, Foreground = B(Engrave) },
            });
            return p;
        }

        // Liniensymbole (Tabler Icons, MIT), Pfade im 24×24-Raster
        private static readonly System.Collections.Generic.Dictionary<string, string> Icons = new()
        {
            ["notebook"] = "M6 4h11a2 2 0 0 1 2 2v12a2 2 0 0 1 -2 2h-11a1 1 0 0 1 -1 -1v-14a1 1 0 0 1 1 -1m3 0v18 M13 8l2 0 M13 12l2 0",
            ["settings"] = "M10.325 4.317c.426 -1.756 2.924 -1.756 3.35 0a1.724 1.724 0 0 0 2.573 1.066c1.543 -.94 3.31 .826 2.37 2.37a1.724 1.724 0 0 0 1.065 2.572c1.756 .426 1.756 2.924 0 3.35a1.724 1.724 0 0 0 -1.066 2.573c.94 1.543 -.826 3.31 -2.37 2.37a1.724 1.724 0 0 0 -2.572 1.065c-.426 1.756 -2.924 1.756 -3.35 0a1.724 1.724 0 0 0 -2.573 -1.066c-1.543 .94 -3.31 -.826 -2.37 -2.37a1.724 1.724 0 0 0 -1.065 -2.572c-1.756 -.426 -1.756 -2.924 0 -3.35a1.724 1.724 0 0 0 1.066 -2.573c-.94 -1.543 .826 -3.31 2.37 -2.37c1 .608 2.296 .07 2.572 -1.065 M9 12a3 3 0 1 0 6 0a3 3 0 0 0 -6 0",
            ["maximize"] = "M4 8v-2a2 2 0 0 1 2 -2h2 M4 16v2a2 2 0 0 0 2 2h2 M16 4h2a2 2 0 0 1 2 2v2 M16 20h2a2 2 0 0 0 2 -2v-2",
            ["download"] = "M4 17v2a2 2 0 0 0 2 2h12a2 2 0 0 0 2 -2v-2 M7 11l5 5l5 -5 M12 4l0 12",
            ["minus"] = "M5 12l14 0",
            ["x"] = "M18 6l-12 12 M6 6l12 12",
        };

        /// <summary>Ein Liniensymbol in der gewünschten Größe und Farbe.</summary>
        public static Control Icon(string name, double size = 16, IBrush? brush = null)
        {
            var c = new Canvas { Width = 24, Height = 24 };
            c.Children.Add(new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(Icons.TryGetValue(name, out var d) ? d : "M0 0"), Stroke = brush ?? B(Text), StrokeThickness = 2, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round });
            return new Viewbox { Width = size, Height = size, Child = c, VerticalAlignment = VerticalAlignment.Center };
        }

        /// <summary>Grundfarben der übrigen Knöpfe und Umschalter (Fluent) wie in CWKey: dunkle Fläche, gewählt = Bernstein.</summary>
        public static void AddResources(IResourceDictionary r)
        {
            r["ButtonBackground"] = B(Btn2);
            r["ButtonBackgroundPointerOver"] = B(Btn2Hover);
            r["ButtonBackgroundPressed"] = B(Border);
            r["ButtonBorderBrush"] = B(Border2);
            r["ButtonBorderBrushPointerOver"] = B(FieldLineHover);
            r["ButtonBorderBrushPressed"] = B(FieldLineHover);
            r["ButtonForeground"] = B(Text);
            r["ButtonForegroundPointerOver"] = B(Colors.White);
            r["ButtonForegroundPressed"] = B(Colors.White);
            r["ButtonBorderThemeThickness"] = new Thickness(1);
            r["RepeatButtonBackground"] = B(Btn2);
            r["RepeatButtonBackgroundPointerOver"] = B(Btn2Hover);
            r["RepeatButtonBorderBrush"] = B(Border2);
            r["ToggleButtonBackground"] = B(Btn2);
            r["ToggleButtonBackgroundPointerOver"] = B(Btn2Hover);
            r["ToggleButtonBackgroundPressed"] = B(Border);
            r["ToggleButtonBorderBrush"] = B(Border2);
            r["ToggleButtonBorderBrushPointerOver"] = B(FieldLineHover);
            r["ToggleButtonForeground"] = B(Text);
            r["ToggleButtonBackgroundChecked"] = B(Amber);
            r["ToggleButtonBackgroundCheckedPointerOver"] = B(AmberHover);
            r["ToggleButtonBackgroundCheckedPressed"] = B(Amber);
            r["ToggleButtonBorderBrushChecked"] = B(Amber);
            r["ToggleButtonBorderBrushCheckedPointerOver"] = B(AmberHover);
            r["ToggleButtonForegroundChecked"] = B(OnAmber);
            r["ToggleButtonForegroundCheckedPointerOver"] = B(OnAmber);
            r["ToggleButtonForegroundCheckedPressed"] = B(OnAmber);
            r["ControlCornerRadius"] = new CornerRadius(6);
        }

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
