// RTTY · FT-991A Edition · DA6NEL — Fenster „Aktion“ (z. B. WWA 01/2027): aktive Sonderstationen, vorläufige Punkte, Liste bearbeiten
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Rtty.Logging;

namespace Rtty.App
{
    /// <summary>Eine Zeile der Stationsliste, berechnet im Hauptfenster.</summary>
    public sealed class AwardRow
    {
        public string Call = "", Country = "", Freq = "", Band = "", Age = "", Source = "", Today = "";
        public long Hz;
        /// <summary>0 = heute auf diesem Band noch offen, 1 = heute schon gearbeitet (Dupe), 2 = für die eigene Klasse nicht erlaubt, 3 = nicht gemeldet</summary>
        public int State;
    }

    public sealed class AwardWindow : Window
    {
        public event Action<AwardRow>? RowChosen;
        /// <summary>Einstellungen oder Liste geändert und gespeichert.</summary>
        public event Action? Saved;
        /// <summary>Andere Aktion gewählt (Dateiname).</summary>
        public event Action<string>? ActionChosen;
        /// <summary>Neue Aktion als Kopie der aktuellen anlegen.</summary>
        public event Action? NewAction;
        private readonly List<(string file, string name)> _actions;
        private readonly string _file;
        private TabControl? _tabs;
        public void ShowSettings() { if (_tabs != null) _tabs.SelectedIndex = 1; }

        private readonly AwardAction _a;
        private Rtty.Settings.AppSettings _s;
        /// <summary>Nach dem Speichern in ⚙ arbeitet das Hauptfenster mit neuen Einstellungen weiter.</summary>
        public void UseSettings(Rtty.Settings.AppSettings s) => _s = s;
        private readonly TextBlock _title = new() { FontSize = 17, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White };
        private readonly TextBlock _period = new() { FontSize = 11, Foreground = Ui.B(Ui.Dim) };
        private readonly TextBlock _points = new() { FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Ui.B(Ui.Text), TextWrapping = TextWrapping.Wrap };
        private readonly ProgressBar _progress = new() { Height = 6, Minimum = 0, Maximum = 1, Margin = new Thickness(0, 4, 0, 0) };
        private readonly StackPanel _rows = new() { Spacing = 1 };
        private readonly TextBlock _empty = new() { FontSize = 12, Foreground = Ui.B(Ui.Dim), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 8) };
        private readonly CheckBox _onlyActive = new() { Content = "Nur gemeldete Stationen", IsChecked = true, FontSize = 11 };
        private static readonly string Cols = "92,*,92,52,62,70,120";

        public AwardWindow(AwardAction a, Rtty.Settings.AppSettings s, List<(string file, string name)> actions, string file)
        {
            _a = a; _s = s; _actions = actions; _file = file;
            Title = a.Name + " – RTTY";
            Width = s.AwardWinW; Height = s.AwardWinH; MinWidth = 600; MinHeight = 360;
            Background = Ui.B(Ui.Panel);
            FontSize = 12;
            Closing += (_, _) => { _s.AwardWinW = Width; _s.AwardWinH = Height; };

            var open = new Button { Content = "hamaward.cloud öffnen", Padding = new Thickness(10, 3), VerticalAlignment = VerticalAlignment.Top };
            open.Click += (_, _) => { try { _ = Launcher.LaunchUriAsync(new Uri(_a.Url)); } catch { } };
            var headText = new StackPanel { Spacing = 1 };
            headText.Children.Add(_title); headText.Children.Add(_period);
            var head = new DockPanel();
            DockPanel.SetDock(open, Dock.Right);
            head.Children.Add(open); head.Children.Add(headText);

            var note = new TextBlock
            {
                Text = "Vorläufig aus dem eigenen Log. Gewertet wird nur, was auf hamaward.cloud unter deinem Rufzeichen erscheint.",
                FontSize = 11, Foreground = Ui.B(Ui.Dim), TextWrapping = TextWrapping.Wrap,
            };
            var pointsBox = new StackPanel { Spacing = 2 };
            pointsBox.Children.Add(_points); pointsBox.Children.Add(_progress); pointsBox.Children.Add(note);
            var pointsCard = new Border { Child = pointsBox, Background = Ui.B(Ui.Btn2), BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 8), Margin = new Thickness(0, 8) };

            var header = new Grid { ColumnDefinitions = new ColumnDefinitions(Cols), Margin = new Thickness(8, 0, 8, 2) };
            string[] hs = { "Rufzeichen", "Land", "Frequenz", "Band", "vor", "Quelle", "Heute gearbeitet" };
            for (int i = 0; i < hs.Length; i++)
            {
                var t = new TextBlock { Text = hs[i].ToUpperInvariant(), FontSize = 10, LetterSpacing = 1, Foreground = Ui.B(Ui.Dim), FontFamily = Ui.Mono };
                Grid.SetColumn(t, i); header.Children.Add(t);
            }
            var listBody = new StackPanel();
            listBody.Children.Add(_rows); listBody.Children.Add(_empty);
            var scroll = new ScrollViewer { Content = listBody };
            var legend = new TextBlock
            {
                Text = "Grün = heute auf diesem Band noch offen · grau = heute schon gearbeitet (Dupe) oder für die eigene Klasse nicht erlaubt · Doppelklick: QSY und Rufzeichen übernehmen",
                FontSize = 11, Foreground = Ui.B(Ui.Dim), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0),
            };
            var listTop = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            DockPanel.SetDock(_onlyActive, Dock.Right);
            listTop.Children.Add(_onlyActive);
            listTop.Children.Add(new TextBlock { Text = "STATIONEN", FontSize = 11, LetterSpacing = 1.5, Foreground = Ui.B(Ui.Dim), FontFamily = Ui.Mono, VerticalAlignment = VerticalAlignment.Center });
            _onlyActive.Click += (_, _) => LastRows();

            var tabs = _tabs = new TabControl { Padding = new Thickness(0) };
            var listPanel = new DockPanel();
            DockPanel.SetDock(listTop, Dock.Top); DockPanel.SetDock(header, Dock.Top); DockPanel.SetDock(legend, Dock.Bottom);
            listPanel.Children.Add(listTop); listPanel.Children.Add(header); listPanel.Children.Add(legend); listPanel.Children.Add(scroll);
            tabs.Items.Add(new TabItem { Header = "Stationen", Content = listPanel, FontSize = 13 });
            tabs.Items.Add(new TabItem { Header = "Einstellungen und Liste", Content = BuildSettings(), FontSize = 13 });

            var root = new DockPanel { Margin = new Thickness(14, 10, 14, 12) };
            DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(pointsCard, Dock.Top);
            root.Children.Add(head); root.Children.Add(pointsCard); root.Children.Add(tabs);
            Content = root;
            UpdateHead();
        }

        private static string Utc(DateTime d) => d.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture) + " UTC";

        private void UpdateHead()
        {
            _title.Text = _a.Name;
            _period.Text = $"{Utc(_a.FromUtc)} – {Utc(_a.ToUtc)} · {string.Join(", ", _a.Modes)} · {string.Join(" ", _a.Bands)}";
            Title = _a.Name + " – RTTY";
        }

        private Control BuildSettings()
        {
            var on = new CheckBox { Content = "Aktion an (Alarmleiste über dem Wasserfall)", IsChecked = _s.AwardOn };
            var rbn = new CheckBox { Content = "Quelle: Reverse Beacon Network (Skimmer weltweit, nur RTTY-Meldungen)", IsChecked = _s.AwardRbn };
            var prev = new CheckBox { Content = "Schon vor dem Beginn ausprobieren (Alarm aktiv, Punkte zählen erst ab Beginn)", IsChecked = _s.AwardPreview };
            var name = new TextBox { Text = _a.Name, Width = 220 };
            var from = new TextBox { Text = _a.FromUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), Width = 150, FontFamily = Ui.Mono };
            var to = new TextBox { Text = _a.ToUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), Width = 150, FontFamily = Ui.Mono };
            var list = new TextBox { Text = _a.ListText(), AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, FontFamily = Ui.Mono, FontSize = 12, Height = 220 };
            var paste = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 90, IsVisible = false, Watermark = "Hier den kopierten Text der Teamseite einfügen …" };
            var status = new TextBlock { FontSize = 11, Foreground = Ui.B(Ui.Ok), TextWrapping = TextWrapping.Wrap };
            var pasteBtn = new Button { Content = "Liste einfügen …", Padding = new Thickness(10, 3) };
            var takeBtn = new Button { Content = "Neue übernehmen", Padding = new Thickness(10, 3), IsVisible = false };
            var resetBtn = new Button { Content = "Standardliste", Padding = new Thickness(10, 3) };
            var save = new Button { Content = "Speichern", Padding = new Thickness(14, 4), Background = Ui.B(Ui.Amber), Foreground = Ui.B(Ui.OnAmber), FontWeight = FontWeight.SemiBold };
            pasteBtn.Click += (_, _) => { paste.IsVisible = takeBtn.IsVisible = true; paste.Focus(); };
            takeBtn.Click += (_, _) =>
            {
                _a.SetListText(list.Text ?? "");
                int n = _a.MergePasted(paste.Text ?? "");
                list.Text = _a.ListText();
                paste.Text = ""; paste.IsVisible = takeBtn.IsVisible = false;
                status.Text = (n == 1 ? "1 neue Station ergänzt – prüfen und speichern" : $"{n} neue Stationen ergänzt – prüfen und speichern");
            };
            resetBtn.Click += (_, _) => { list.Text = AwardAction.WwaJan2027().ListText(); status.Text = "Standardliste geladen – zum Übernehmen speichern"; };
            save.Click += (_, _) =>
            {
                bool okF = DateTime.TryParseExact((from.Text ?? "").Trim(), "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var f);
                bool okT = DateTime.TryParseExact((to.Text ?? "").Trim(), "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t);
                if (!okF || !okT || t <= f)
                {
                    status.Foreground = Ui.B(Ui.Bad);
                    status.Text = "Zeitraum ungültig (Schreibweise 2027-01-01 00:00)";
                    return;
                }
                _a.Name = string.IsNullOrWhiteSpace(name.Text) ? _a.Name : name.Text.Trim();
                _a.FromUtc = DateTime.SpecifyKind(f, DateTimeKind.Utc);
                _a.ToUtc = DateTime.SpecifyKind(t.AddSeconds(59), DateTimeKind.Utc);
                _a.SetListText(list.Text ?? "");
                _s.AwardOn = on.IsChecked == true; _s.AwardRbn = rbn.IsChecked == true; _s.AwardPreview = prev.IsChecked == true;
                status.Foreground = Ui.B(Ui.Ok);
                status.Text = $"Gespeichert: {_a.Stations.Count} Einträge in der Liste";
                UpdateHead();
                Saved?.Invoke();
            };

            Control Row(string label, Control c)
            {
                var g = new DockPanel { Margin = new Thickness(0, 2) };
                var l = new TextBlock { Text = label, Width = 120, VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.B(Ui.Dim) };
                DockPanel.SetDock(l, Dock.Left);
                c.HorizontalAlignment = HorizontalAlignment.Left;
                g.Children.Add(l); g.Children.Add(c);
                return g;
            }
            var period = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            period.Children.Add(from); period.Children.Add(new TextBlock { Text = "–", VerticalAlignment = VerticalAlignment.Center }); period.Children.Add(to);
            period.Children.Add(new TextBlock { Text = "UTC", VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.B(Ui.Dim) });
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 4) };
            buttons.Children.Add(pasteBtn); buttons.Children.Add(takeBtn); buttons.Children.Add(resetBtn);
            var listHint = new TextBlock
            {
                Text = "Eine Station je Zeile: Rufzeichen, dann Land. Platzhalter möglich (? = ein Zeichen, * = beliebig viele), besser aber jedes Rufzeichen einzeln wie auf der Teamseite.",
                FontSize = 11, Foreground = Ui.B(Ui.Dim), TextWrapping = TextWrapping.Wrap,
            };
            // Aktion wählen oder neue anlegen (z. B. WWA im Juni als Kopie von WWA 01)
            var pick = new ComboBox { MinWidth = 220 };
            foreach (var (f, n) in _actions) pick.Items.Add(new ComboBoxItem { Content = n, Tag = f });
            pick.SelectedIndex = Math.Max(0, _actions.FindIndex(x => string.Equals(x.file, _file, StringComparison.OrdinalIgnoreCase)));
            pick.SelectionChanged += (_, _) => { if (pick.SelectedItem is ComboBoxItem { Tag: string f } && !string.Equals(f, _file, StringComparison.OrdinalIgnoreCase)) ActionChosen?.Invoke(f); };
            var newBtn = new Button { Content = "Neue Aktion (Kopie) …", Padding = new Thickness(10, 3) };
            ToolTip.SetTip(newBtn, "Kopiert Liste und Regeln dieser Aktion, z. B. für WWA im Juni – danach Name und Zeitraum anpassen und speichern");
            newBtn.Click += (_, _) => NewAction?.Invoke();
            var pickRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            pickRow.Children.Add(pick); pickRow.Children.Add(newBtn);
            var autoHint = new TextBlock
            {
                Text = "Beim Start wählt das Programm selbst die laufende Aktion (oder die, die in den nächsten 14 Tagen beginnt). Dateien: %APPDATA%\\RTTY-FT991A\\Aktionen.",
                FontSize = 11, Foreground = Ui.B(Ui.Dim), TextWrapping = TextWrapping.Wrap,
            };
            var p = new StackPanel { Spacing = 4, Margin = new Thickness(2, 8) };
            p.Children.Add(Row("Aktion", pickRow));
            p.Children.Add(autoHint);
            p.Children.Add(new Border { Height = 1, Background = Ui.B(Ui.Border), Margin = new Thickness(0, 6) });
            p.Children.Add(on); p.Children.Add(rbn); p.Children.Add(prev);
            p.Children.Add(Row("Name", name));
            p.Children.Add(Row("Zeitraum", period));
            p.Children.Add(new TextBlock { Text = "RUFZEICHENLISTE", FontSize = 11, LetterSpacing = 1.5, Foreground = Ui.B(Ui.Dim), FontFamily = Ui.Mono, Margin = new Thickness(0, 8, 0, 0) });
            p.Children.Add(listHint); p.Children.Add(list); p.Children.Add(buttons); p.Children.Add(paste);
            var saveRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 6) };
            saveRow.Children.Add(save); saveRow.Children.Add(status);
            p.Children.Add(saveRow);
            return new ScrollViewer { Content = p };
        }

        private List<AwardRow> _last = new();

        /// <summary>Punkte und Zeilen anzeigen (vom Hauptfenster alle 2 s).</summary>
        public void Show(string points, double progress, List<AwardRow> rows)
        {
            _points.Text = points;
            _progress.Value = Math.Clamp(progress, 0, 1);
            _last = rows;
            LastRows();
        }

        private void LastRows()
        {
            _rows.Children.Clear();
            int shown = 0;
            foreach (var r in _last)
            {
                if (_onlyActive.IsChecked == true && r.State == 3) continue;
                _rows.Children.Add(RowView(r));
                shown++;
            }
            _empty.IsVisible = shown == 0;
            _empty.Text = "In den letzten 15 Minuten wurde keine Station der Liste in RTTY gemeldet (RBN, Cluster oder selbst gehört).";
        }

        private Control RowView(AwardRow r)
        {
            IBrush callB = r.State switch
            {
                0 => Ui.B(Ui.Ok),
                1 => Ui.B(Ui.Dim),
                2 => new SolidColorBrush(Color.FromRgb(0x6A, 0x72, 0x80)),
                _ => Ui.B(Ui.Dim),
            };
            IBrush textB = r.State == 0 ? Ui.B(Ui.Text) : Ui.B(Ui.Dim);
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Cols) };
            string[] v = { r.Call, r.Country, r.Freq, r.Band, r.Age, r.Source, r.Today };
            for (int i = 0; i < v.Length; i++)
            {
                var t = new TextBlock
                {
                    Text = v[i], FontSize = 12, Foreground = i == 0 ? callB : textB, TextTrimming = TextTrimming.CharacterEllipsis,
                    FontFamily = i is 0 or 2 or 3 or 4 ? Ui.Mono : FontFamily.Default, FontWeight = i == 0 && r.State == 0 ? FontWeight.Bold : FontWeight.Normal,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(t, i); g.Children.Add(t);
            }
            var b = new Border
            {
                Child = g, Padding = new Thickness(8, 5), CornerRadius = new CornerRadius(5),
                Background = r.State == 0 ? new SolidColorBrush(Color.FromArgb(0x22, Ui.Ok.R, Ui.Ok.G, Ui.Ok.B)) : Ui.B(Ui.Btn2),
                Cursor = r.Hz > 0 ? new Cursor(StandardCursorType.Hand) : Cursor.Default,
            };
            if (r.Hz > 0)
            {
                ToolTip.SetTip(b, "Doppelklick: Frequenz einstellen und Rufzeichen übernehmen");
                b.DoubleTapped += (_, _) => RowChosen?.Invoke(r);
            }
            return b;
        }
    }
}
