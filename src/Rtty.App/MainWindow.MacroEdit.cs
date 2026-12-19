// RTTY · FT-991A Edition · DA6NEL — Makros direkt in der Leiste bearbeiten (aus CWKey FT-991A Edition 0.9.9)
// SPDX-License-Identifier: GPL-3.0-or-later
//
// Ein kleiner Stift in jeder Makrotaste (so groß wie das ↻ der CQ-Automatik, folgt der Makro-Schrift) öffnet ein
// kleines Fenster direkt über der Taste: Name, Text, Platzhalter, Vorschau. Rechtsklick auf die Taste öffnet dasselbe.
// Gespeichert wird in dieselben Makros wie unter ⚙ › Makros.

using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Rtty.Settings;

namespace Rtty.App
{
    public sealed partial class MainWindow
    {
        private readonly Button[] _penButtons = new Button[8];
        private readonly Grid[] _macroSlots = new Grid[8];
        private Border? _macroCard;
        private OverlayLayer? _macroLayer;
        private TextBox _mpName = null!, _mpText = null!;
        private TextBlock _mpKey = null!, _mpBank = null!, _mpPreview = null!;
        private Border _mpKeyBox = null!;
        private int _mpIndex = -1;

        private static readonly string[] MacroPlaceholders = { "{CALL}", "{MYCALL}", "{RST}", "{NAME}", "{MYNAME}", "{QTH}", "{LOC}", "{NR}", "{EXCH}", "\\n" };

        /// <summary>Stift: gleiche Höhe und Strichstärke wie das ↻ (Großbuchstabenhöhe der Makro-Schrift, Strich 1,3).</summary>
        private static Path PenIcon(IBrush brush, double size) => new()
        {
            Data = Geometry.Parse("M17,3 A2.85,2.83 0 1 1 21,7 L7.5,20.5 L2,22 L3.5,16.5 Z"),
            Stroke = brush, StrokeThickness = 1.3, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
            Width = size, Height = size, Stretch = Stretch.Uniform,
        };

        private static readonly IBrush PenFaint = new SolidColorBrush(Color.FromArgb(0x80, Ui.Dim.R, Ui.Dim.G, Ui.Dim.B));

        /// <summary>Platz einer Makrotaste: die Taste, darin rechts der Stift (bei F1 links neben dem ↻).</summary>
        private Control BuildMacroSlot(int i, Button b)
        {
            var pen = new Button
            {
                MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), CornerRadius = new CornerRadius(3),
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            };
            foreach (var k in new[] { "ButtonBackgroundPointerOver", "ButtonBackgroundPressed" }) pen.Resources[k] = Brushes.Transparent;
            foreach (var k in new[] { "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed" }) pen.Resources[k] = Brushes.Transparent;
            pen.PointerEntered += (_, _) => pen.Content = PenIcon(Ui.B(Ui.Accent), CqIconSize);
            pen.PointerExited += (_, _) => pen.Content = PenIcon(PenFaint, CqIconSize);
            ToolTip.SetTip(pen, "Dieses Makro bearbeiten (auch Rechtsklick auf die Taste)");
            pen.Click += (_, e) => { e.Handled = true; OpenMacroEditor(i); };
            b.ContextRequested += (_, e) => { e.Handled = true; OpenMacroEditor(i); };
            _penButtons[i] = pen;
            var slot = new Grid();
            slot.Children.Add(b);
            if (i == 0) AddCqToSlot(slot);   // F1: ↻ der CQ-Automatik und Balken der Hörpause
            slot.Children.Add(pen);
            _macroSlots[i] = slot;
            return slot;
        }

        /// <summary>Stifte an die Makro-Schrift anpassen; Platz rechts in den Tasten freihalten.</summary>
        private void UpdatePenLook()
        {
            double sz = CqIconSize, box = sz + 6;
            for (int i = 0; i < 8; i++)
            {
                var pen = _penButtons[i];
                if (pen == null) continue;
                pen.Width = pen.Height = box;
                pen.Content = PenIcon(pen.IsPointerOver ? Ui.B(Ui.Accent) : PenFaint, sz);
                // F1 mit ↻ (nur wo die CQ-Automatik gilt): Stift links daneben, sonst wie die anderen Tasten
                bool loop = i == 0 && _cqToggle?.IsVisible == true;
                pen.Margin = new Thickness(0, 4, loop ? 11 + box + 2 : 9, 0);
                if (i < _macroButtons.Count) _macroButtons[i].Padding = new Thickness(12, 9, loop ? 11 + 2 * box + 6 : 9 + box + 4, 5);
            }
        }

        private Control BuildMacroEditor()
        {
            _mpKey = new TextBlock { FontFamily = Ui.Mono, FontSize = 11, Foreground = Ui.B(Ui.Accent) };
            _mpKeyBox = new Border { Child = _mpKey, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(5, 0), VerticalAlignment = VerticalAlignment.Center };
            var title = new TextBlock { Text = Lang.T("Modifica macro", "Edit macro", "Makro bearbeiten"), FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            _mpBank = new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            var head = new DockPanel();
            DockPanel.SetDock(_mpKeyBox, Dock.Left); DockPanel.SetDock(title, Dock.Left);
            head.Children.AddRange(new Control[] { _mpKeyBox, title, _mpBank });

            _mpName = new TextBox { FontSize = 13, MinHeight = 28, Padding = new Thickness(6, 3), MaxLength = 24 };
            _mpText = new TextBox { FontFamily = Ui.Mono, FontSize = 13, MinHeight = 44, Padding = new Thickness(6, 4), TextWrapping = TextWrapping.Wrap, AcceptsReturn = false };
            _mpText.TextChanged += (_, _) => UpdateMacroPreview();
            var form = new Grid { ColumnDefinitions = new ColumnDefinitions("52,*"), RowDefinitions = new RowDefinitions("Auto,Auto") };
            TextBlock L(string t, int row) { var l = new TextBlock { Text = t, FontSize = 12, Foreground = Ui.B(Ui.Dim), VerticalAlignment = row == 0 ? VerticalAlignment.Center : VerticalAlignment.Top, Margin = new Thickness(0, row == 0 ? 0 : 13, 0, 0) }; Grid.SetRow(l, row); return l; }
            Grid.SetColumn(_mpName, 1); Grid.SetColumn(_mpText, 1); Grid.SetRow(_mpText, 1); _mpText.Margin = new Thickness(0, 6, 0, 0);
            form.Children.AddRange(new Control[] { L(Lang.T("Nome", "Name", "Name"), 0), _mpName, L(Lang.T("Testo", "Text", "Text"), 1), _mpText });

            var chips = new WrapPanel { Margin = new Thickness(52, 0, 0, 0) };
            foreach (var ph in MacroPlaceholders)
            {
                var c = new Button { Content = ph, FontFamily = Ui.Mono, FontSize = 11, Padding = new Thickness(6, 1), MinHeight = 0, Margin = new Thickness(0, 0, 5, 5), CornerRadius = new CornerRadius(5) };
                c.Click += (_, _) => InsertPlaceholder(ph);
                chips.Children.Add(c);
            }
            _mpPreview = new TextBlock { FontFamily = Ui.Mono, FontSize = 11, Foreground = Ui.B(Ui.Ok), TextWrapping = TextWrapping.Wrap };
            var prev = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(52, 0, 0, 0), Spacing = 4 };
            prev.Children.Add(new TextBlock { Text = Lang.T("Trasmette:", "Sends:", "Wird gesendet:"), FontSize = 11, Foreground = Ui.B(Ui.Dim) });
            prev.Children.Add(_mpPreview);

            var all = new Button { Content = Lang.T("Tutte le macro …", "All macros …", "Alle Makros …"), FontSize = 11, Foreground = Ui.B(Ui.Accent), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
            all.Click += (_, _) => { CloseMacroEditor(); OpenMacroSettings(); };
            var cancel = new Button { Content = Lang.T("Annulla (Esc)", "Cancel (Esc)", "Abbrechen (Esc)"), FontSize = 12, Padding = new Thickness(10, 3) };
            cancel.Click += (_, _) => CloseMacroEditor();
            var save = new Button { Content = Lang.T("Salva (Invio)", "Save (Enter)", "Speichern (Enter)"), FontSize = 12, FontWeight = FontWeight.SemiBold, Padding = new Thickness(12, 3), Background = Ui.B(Ui.Log), Foreground = Brushes.White };
            save.Click += (_, _) => SaveMacroEditor();
            var foot = new DockPanel();
            DockPanel.SetDock(all, Dock.Left); DockPanel.SetDock(save, Dock.Right); DockPanel.SetDock(cancel, Dock.Right);
            cancel.Margin = new Thickness(0, 0, 8, 0);
            foot.Children.AddRange(new Control[] { all, save, cancel, new Border() });

            var stack = new StackPanel { Spacing = 8 };
            stack.Children.AddRange(new Control[] { head, form, chips, prev, new Border { Height = 1, Background = Ui.B(Ui.Border) }, foot });
            var card = new Border
            {
                Child = stack, Width = 440, Padding = new Thickness(14, 12), CornerRadius = new CornerRadius(8),
                Background = Ui.B(Ui.Panel), BorderBrush = Ui.B(Ui.AccentBorder), BorderThickness = new Thickness(1),
                BoxShadow = BoxShadows.Parse("0 8 24 0 #8C000000"), Margin = new Thickness(0, 0, 0, 6),
            };
            card.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { CloseMacroEditor(); e.Handled = true; }
                else if (e.Key == Key.Enter) { SaveMacroEditor(); e.Handled = true; }
            };
            return card;
        }

        private void OpenMacroEditor(int i)
        {
            if (i < 0 || i > 7 || _macroSlots[i] == null) return;
            int bank = Math.Clamp(_s.MacroBank, 0, AppSettings.BankCount - 1);
            var m = _s.Macros[bank * 8 + i];
            if (_macroCard == null)
            {
                _macroCard = (Border)BuildMacroEditor();
                // Klick daneben verwirft (wie ein Popup), ohne den Klick selbst zu schlucken
                AddHandler(PointerPressedEvent, (_, e) =>
                {
                    if (_macroCard?.Parent == null) return;
                    if (e.Source is Visual v && (v == _macroCard || _macroCard.IsVisualAncestorOf(v))) return;
                    CloseMacroEditor();
                }, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
            }
            _mpIndex = bank * 8 + i;
            var accent = BankColor(bank);
            _mpKey.Text = $"F{i + 1}";
            _mpKeyBox.BorderBrush = new SolidColorBrush(accent);
            _mpKeyBox.Background = new SolidColorBrush(Color.FromArgb(0x30, accent.R, accent.G, accent.B));
            _mpBank.Text = "● " + BankName(bank);
            _mpBank.Foreground = new SolidColorBrush(accent);
            _mpName.Text = m.Label;
            _mpText.Text = m.Text.Replace("\n", "\\n");
            UpdateMacroPreview();
            // im Fenster über allem (Overlay), direkt über der Taste, nicht über den Fensterrand hinaus
            var slot = _macroSlots[i];
            _macroLayer = OverlayLayer.GetOverlayLayer(slot);
            if (_macroLayer == null) return;
            if (_macroCard.Parent == null) _macroLayer.Children.Add(_macroCard);
            _macroCard.Measure(Size.Infinity);
            var at = slot.TranslatePoint(new Point(0, 0), _macroLayer) ?? new Point(0, 0);
            double w = _macroCard.DesiredSize.Width, h = _macroCard.DesiredSize.Height;
            double room = _macroLayer.Bounds.Width > 0 ? _macroLayer.Bounds.Width : Bounds.Width;   // Overlay beim ersten Öffnen evtl. noch ohne Größe
            double left = Math.Clamp(at.X + slot.Bounds.Width / 2 - 104, 4, Math.Max(4, room - w - 4));
            Canvas.SetLeft(_macroCard, left);
            Canvas.SetTop(_macroCard, Math.Max(4, at.Y - h));
            _mpText.Focus();
            _mpText.CaretIndex = (_mpText.Text ?? "").Length;
        }

        private void CloseMacroEditor()
        {
            if (_macroCard?.Parent is Panel p) p.Children.Remove(_macroCard);
            _mpIndex = -1;
        }

        private void SaveMacroEditor()
        {
            if (_mpIndex < 0 || _mpIndex >= _s.Macros.Count) { CloseMacroEditor(); return; }
            var m = _s.Macros[_mpIndex];
            m.Label = (_mpName.Text ?? "").Trim();
            m.Text = (_mpText.Text ?? "").Replace("\\n", "\n");
            CloseMacroEditor();
            try { _s.Save(); } catch { }
            RefreshMacros();
        }

        /// <summary>Platzhalter an der Schreibmarke einfügen.</summary>
        private void InsertPlaceholder(string ph)
        {
            string t = _mpText.Text ?? "";
            int at = Math.Clamp(_mpText.CaretIndex, 0, t.Length);
            string pre = at > 0 && t[at - 1] != ' ' ? " " : "", post = at < t.Length && t[at] != ' ' ? " " : "";
            _mpText.Text = t[..at] + pre + ph + post + t[at..];
            _mpText.Focus();
            _mpText.CaretIndex = at + pre.Length + ph.Length + post.Length;
        }

        /// <summary>Was mit dem aktuellen Rufzeichen gesendet würde.</summary>
        private void UpdateMacroPreview()
        {
            if (_mpPreview == null) return;
            string raw = (_mpText.Text ?? "").Replace("\\n", " ↵ ");
            if ((_call.Text ?? "").Trim().Length == 0) raw = raw.Replace("{CALL}", "DL1ABC");
            _mpPreview.Text = Expand(raw).Trim();
        }

        /// <summary>Einstellungen auf der Seite Makros öffnen.</summary>
        private void OpenMacroSettings() => _ = OpenSettings("Makros");
    }
}
