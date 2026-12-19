// RTTY · FT-991A Edition · DA6NEL — ein Makro bearbeiten (Rechtsklick auf die Taste)
// SPDX-License-Identifier: GPL-3.0-or-later

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Rtty.Settings;

namespace Rtty.App
{
    public sealed class MacroEditWindow : Window
    {
        public MacroEditWindow(Macro m, string title)
        {
            Title = "Makro bearbeiten · " + title;
            Width = 620; Height = 330; CanResize = false;
            Background = Ui.B(Ui.Bg);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var label = Ui.Input(m.Label, "Beschriftung", 15);
            var text = new TextBox
            {
                Text = m.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 120, FontFamily = Ui.Mono, FontSize = 15,
                Background = Ui.B(Ui.Panel), Foreground = Ui.B(Ui.Text),
            };
            var hint = new TextBlock
            {
                Text = "Platzhalter: {MYCALL} {MYNAME} {LOC} {CALL} {NAME} {QTH} {RST} {EXCH} {NR}. Zeilenumbruch = neue Zeile beim Senden.",
                TextWrapping = TextWrapping.Wrap, FontSize = 12, Foreground = Ui.B(Ui.Faint),
            };
            var ok = Ui.Btn("Speichern", primary: true);
            var cancel = Ui.Btn("Abbrechen");
            ok.Click += (_, _) => Close(new Macro { Label = (label.Text ?? "").Trim(), Text = (text.Text ?? "").Replace("\r\n", "\n") });
            cancel.Click += (_, _) => Close(null);
            Content = new StackPanel
            {
                Margin = new Thickness(16), Spacing = 10,
                Children =
                {
                    Ui.Label("BESCHRIFTUNG"), label, Ui.Label("TEXT"), text, hint,
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, ok } },
                },
            };
        }
    }
}
