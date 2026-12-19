// RTTY · FT-991A Edition · DA6NEL — Info: Version, Herkunft (IonoTTY), Bearbeitung durch DA6NEL, Lizenz
// SPDX-License-Identifier: GPL-3.0-or-later

using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Rtty.App
{
    public sealed class InfoWindow : Window
    {
        public InfoWindow()
        {
            string ver = typeof(InfoWindow).Assembly.GetName().Version?.ToString(3) ?? "";
            Title = "Info · RTTY FT-991A Edition";
            Width = 560; Height = 520; CanResize = false;
            Background = Ui.B(Ui.Bg);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            TextBlock T(string s, double size = 12.5, IBrush? fg = null, FontWeight w = FontWeight.Normal) =>
                new() { Text = s, FontSize = size, Foreground = fg ?? Ui.B(Ui.Text), FontWeight = w, TextWrapping = TextWrapping.Wrap };
            Button Link(string text, string url)
            {
                var b = new Button
                {
                    Content = text, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                    Foreground = Ui.B(Ui.Accent), FontSize = 12.5, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
                };
                b.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { } };
                return b;
            }

            var p = new StackPanel { Spacing = 8, Margin = new Thickness(24, 20) };
            p.Children.Add(T("RTTY · FT-991A Edition · DA6NEL", 18, Ui.B(Ui.Accent), FontWeight.SemiBold));
            p.Children.Add(T("Version " + ver + " · Windows", 12, Ui.B(Ui.Dim)));
            p.Children.Add(T("RTTY-Programm für den Yaesu FT-991A: drei Decoder mit Abstimmung pro Zeichen, AFSK in DATA-LSB, CAT, Makros, Contest, Logbuch und DX-Cluster."));

            p.Children.Add(T("Original", 13, Ui.B(Ui.Mark), FontWeight.SemiBold));
            p.Children.Add(T("Decoder, Modulator und Spektrum stammen aus IonoTTY von OK2ZAW (GPL-3.0). Teile des Decoderkerns stammen aus IonoSpotter von OK1HRA, das neuronale Netz aus DeepRTTY von e04 (MIT)."));
            p.Children.Add(Link("github.com/ok2zaw/IonoTTY", "https://github.com/ok2zaw/IonoTTY"));

            p.Children.Add(T("Bearbeitet von DA6NEL", 13, Ui.B(Ui.Mark), FontWeight.SemiBold));
            p.Children.Add(T("Diese Edition wurde von DA6NEL (Daniel Gappel) bearbeitet und erweitert. Neu sind die Abstimmung der Decoder A/B/C, die Kontextkorrektur und die Oberfläche. CAT, Makros, Contest und Logbuch kommen aus der CWKey FT-991A Edition. Geänderte Dateien tragen den Vermerk DA6NEL."));
            p.Children.Add(Link("github.com/da6nel/rtty-ft991a", "https://github.com/da6nel/rtty-ft991a"));

            p.Children.Add(T("Lizenz", 13, Ui.B(Ui.Mark), FontWeight.SemiBold));
            p.Children.Add(T("GNU General Public License v3.0 oder später. Dieses Programm wird ohne jede Gewährleistung bereitgestellt. Einzelheiten stehen in LICENSE.txt und THIRD-PARTY-NOTICES.txt im Programmordner.", 12, Ui.B(Ui.Dim)));

            var ok = Ui.Btn("Schließen", primary: true);
            ok.HorizontalAlignment = HorizontalAlignment.Right;
            ok.Click += (_, _) => Close();
            p.Children.Add(ok);
            Content = new ScrollViewer { Content = p };
        }
    }
}
