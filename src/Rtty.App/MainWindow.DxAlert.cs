// RTTY · FT-991A Edition · DA6NEL (übernommen aus CWKey FT-991A Edition 0.9.12) — DX-Alarm mit eigener Wunschliste (nur optisch, kein Ton).
// Quellen wie bei den Aktionen: Reverse Beacon Network, eigener DX-Cluster, eigener Decoder; hier nur RTTY.
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Rtty.Logging;
using Rtty.Rig;

namespace Rtty.App
{
    public sealed partial class MainWindow
    {
        private sealed class DxSeen
        {
            public string Call = "", Info = "", Source = "";
            public long Hz;
            public DateTime Utc, FirstUtc;
        }

        internal static readonly Color DxBlue = Color.FromRgb(0x5A, 0xD2, 0xFF);

        private readonly AwardAction _dxList = new() { Name = "DX", Stations = new List<AwardStation>() };
        private string? _dxListText;
        private readonly Dictionary<string, DxSeen> _dxSeen = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _dxHidden = new(StringComparer.OrdinalIgnoreCase);
        private readonly StringBuilder _dxHeard = new();
        private Border? _dxBar, _dxTextBox;
        private TextBlock? _dxText;
        private DxSeen? _dxShown;
        private Button? _dxBtn;
        private DxWindow? _dxWin;

        /// <summary>Wunschliste aus den Einstellungen übernehmen, wenn sie sich geändert hat.</summary>
        private bool DxActive
        {
            get
            {
                if (!ReferenceEquals(_dxListText, _s.DxAlertList)) { _dxListText = _s.DxAlertList; _dxList.SetListText(_s.DxAlertList ?? ""); }
                return _s.DxAlertOn && _dxList.Stations.Count > 0;
            }
        }

        private Button BuildDxButton()
        {
            _dxBtn = Ui.Btn("DX");
            ToolTip.SetTip(_dxBtn, "DX-Alarm: eigene Wunschliste (nur optisch). Leuchtet, wenn die Liste aktiv ist");
            _dxBtn.Click += (_, _) => OpenDxWindow();
            return _dxBtn;
        }

        /// <summary>Leiste über dem Wasserfall; nur zu sehen, solange eine gewünschte Station gemeldet ist.</summary>
        private Control BuildDxBar()
        {
            var nameBox = new Border
            {
                Child = new TextBlock { Text = "DX-ALARM", FontSize = 11, FontFamily = Ui.Mono, LetterSpacing = 1, Foreground = Ui.B(Ui.OnAmber), FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center },
                Background = Ui.B(DxBlue), CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 2), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0),
            };
            _dxText = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Ui.B(DxBlue) };
            _dxTextBox = new Border { Child = _dxText, Background = Brushes.Transparent, CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 2), Cursor = new Cursor(StandardCursorType.Hand) };
            ToolTip.SetTip(_dxTextBox, "Klick: Frequenz einstellen und Rufzeichen übernehmen");
            _dxTextBox.PointerPressed += (_, e) => { if (e.GetCurrentPoint(_dxTextBox).Properties.IsLeftButtonPressed && _dxShown != null) AwardGo(_dxShown.Call, _dxShown.Hz); };
            var list = new Button { Content = "Liste ›", Padding = new Thickness(10, 8, 10, 3), FontSize = 11, Foreground = Ui.B(DxBlue), VerticalAlignment = VerticalAlignment.Center, Classes = { "led" } };
            list.Click += (_, _) => OpenDxWindow();
            var hide = new Button { Content = "✕", Padding = new Thickness(8, 4), FontSize = 11, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center };
            ToolTip.SetTip(hide, "Diese Station auf diesem Band bis zum nächsten Start nicht mehr zeigen");
            hide.Click += (_, _) => { if (_dxShown != null) { _dxHidden.Add(DxKey(_dxShown)); DxTick(); } };
            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            right.Children.Add(list); right.Children.Add(hide);
            var dock = new DockPanel();
            DockPanel.SetDock(nameBox, Dock.Left); DockPanel.SetDock(right, Dock.Right);
            dock.Children.Add(nameBox); dock.Children.Add(right); dock.Children.Add(_dxTextBox);
            return _dxBar = new Border
            {
                Child = dock, Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(6, 4), CornerRadius = new CornerRadius(7),
                Background = Ui.B(Ui.Panel), BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(1), IsVisible = false,
            };
        }

        private static string DxKey(DxSeen s) => s.Call + "|" + Adif.Band(s.Hz);

        private void DxHeardText(string t)
        {
            if (!DxActive) return;
            _dxHeard.Append(t);
            if (_dxHeard.Length > 400) _dxHeard.Remove(0, _dxHeard.Length - 200);
        }

        private void DxSpot(string call, long hz, DateTime utc, string source)
        {
            if (hz <= 0 || _dxList.Match(call) is not { } st) return;
            // je Band ein Eintrag: Stationen funken oft auf mehreren Bändern gleichzeitig
            string c = call.ToUpperInvariant(), key = c + "|" + Adif.Band(hz);
            if (_dxSeen.TryGetValue(key, out var old))
            {
                if (utc < old.Utc) return;
                old.Hz = hz; old.Utc = utc; old.Source = source;
                return;
            }
            string info = st.Country.Length > 0 ? st.Country : _st.Cty?.Check(c).Entity?.Name ?? "";
            _dxSeen[key] = new DxSeen { Call = c, Info = info, Hz = hz, Utc = utc, FirstUtc = DateTime.UtcNow, Source = source };
        }

        /// <summary>Etwa alle 2 s: Meldungen sammeln, Leiste und Fenster aktualisieren.</summary>
        private void DxTick()
        {
            if (_dxBar == null) return;
            bool on = DxActive;
            if (_dxBtn != null) Ui.SetLed(_dxBtn, on);
            if (!on) { _dxSeen.Clear(); _dxHeard.Clear(); _dxShown = null; _dxBar.IsVisible = false; _dxWin?.Show(new List<AwardRow>()); return; }
            var now = DateTime.UtcNow;
            foreach (var (sp, src) in _awardSpots.Recent(now - AwardMaxAge))
                if (src != "RBN" || _s.DxAlertRbn) DxSpot(sp.Call, sp.FrequencyHz, sp.Utc, src);
            if (_dxHeard.Length > 0 && _st.Rig.FreqA > 0)
            {
                string txt = _dxHeard.ToString().ToUpperInvariant();
                _dxHeard.Clear();
                foreach (Match m in AwardToken.Matches(txt))
                    if (_st.Cty?.Check(m.Value).Valid != false) DxSpot(m.Value, AwardMarkHz(_st.Rig.FreqA), now, "gehört");
            }
            foreach (var k in _dxSeen.Where(p => now - p.Value.Utc > AwardMaxAge || _dxList.Match(p.Value.Call) == null).Select(p => p.Key).ToList()) _dxSeen.Remove(k);

            var rows = new List<AwardRow>();
            DxSeen? best = null;
            var log = _dxSeen.Count > 0 ? MainLog.Entries() : new List<LogEntry>();
            foreach (var s in _dxSeen.Values.OrderByDescending(x => x.FirstUtc).ThenByDescending(x => x.Utc))
            {
                string band = Adif.Band(s.Hz);
                var lc = License.Check(_s.LicenseClass, s.Hz);
                // gearbeitet zählt nur in RTTY; im Contest-Betrieb zusätzlich das Contest-Log
                string id = MainLog.Base(s.Call);
                var bands = log.Where(q => string.Equals(q.Mode, "RTTY", StringComparison.OrdinalIgnoreCase) && MainLog.Base(q.Call) == id)
                    .Select(q => q.Band.ToLowerInvariant()).Where(b => b.Length > 0).Distinct().Reverse().ToList();
                bool here = bands.Contains(band.ToLowerInvariant()) || (_s.ContestMode && _contest?.IsDupe(s.Call, s.Hz) == true);
                int st = !lc.Unset && !lc.Allowed ? 2 : here ? 1 : 0;
                if (st == 0 && best == null && !_dxHidden.Contains(DxKey(s))) best = s;
                rows.Add(new AwardRow
                {
                    Call = s.Call, Country = s.Info, Hz = s.Hz, Freq = AwardKhz(s.Hz), Band = PrettyBand(band), Age = AwardAge(now - s.Utc), Source = s.Source, State = st,
                    Today = st == 2 ? $"nicht für Klasse {lc.ClassName}"
                        : bands.Count == 0 ? "neu" : string.Join(", ", bands.Select(PrettyBand)),
                });
            }
            _dxShown = best;
            _dxBar.IsVisible = best != null;
            if (best != null)
            {
                string band = PrettyBand(Adif.Band(best.Hz));
                bool fresh = (now - best.FirstUtc).TotalSeconds < 60;
                _dxText!.Text = $"●  {best.Call}" + (best.Info.Length > 0 ? $"  ·  {best.Info}" : "") + $"  ·  {AwardKhz(best.Hz)} kHz  ·  {band}  ·  "
                    + ((now - best.Utc).TotalSeconds < 60 ? "gerade" : "vor " + AwardAge(now - best.Utc)) + $"  ·  {best.Source}  —  "
                    + $"auf {band} in RTTY noch nicht gearbeitet";
                _dxTextBox!.Background = new SolidColorBrush(Color.FromArgb(fresh ? (byte)0x40 : (byte)0x1C, DxBlue.R, DxBlue.G, DxBlue.B));
                _dxBar.BorderBrush = fresh ? Ui.B(DxBlue) : Ui.B(Ui.Border);
            }
            _dxWin?.Show(rows);
        }

        private void OpenDxWindow()
        {
            if (_dxWin != null) { _dxWin.Activate(); return; }
            var w = new DxWindow(_s);
            w.RowChosen += r => { w.Close(); AwardGo(r.Call, r.Hz); };
            w.Saved += () => { _dxHidden.Clear(); AwardSave(); AwardTick(); DxTick(); };
            w.Closed += (_, _) => _dxWin = null;
            _dxWin = w;
            w.Show(this);
            DxTick();
        }
    }

    /// <summary>Fenster „DX-Alarm“: gemeldete Stationen der Wunschliste und die Liste zum Bearbeiten.</summary>
    public sealed class DxWindow : Window
    {
        public event Action<AwardRow>? RowChosen;
        public event Action? Saved;
        private readonly StackPanel _rows = new() { Spacing = 1 };
        private readonly TextBlock _empty = new() { FontSize = 12, Foreground = Ui.B(Ui.Dim), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 6) };
        private const string Cols = "100,*,88,58,62,76,150";
        private Rtty.Settings.AppSettings _s;
        /// <summary>Nach dem Speichern in ⚙ arbeitet das Hauptfenster mit neuen Einstellungen weiter.</summary>
        public void UseSettings(Rtty.Settings.AppSettings s) => _s = s;

        public DxWindow(Rtty.Settings.AppSettings s)
        {
            Title = "DX-Alarm – RTTY";
            Width = 760; Height = 600; MinWidth = 660; MinHeight = 420;
            Background = Ui.B(Ui.Panel); FontSize = 12;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            TextBlock Cap(string t) => new() { Text = t, FontSize = 11, LetterSpacing = 1.5, Foreground = Ui.B(Ui.Dim), FontFamily = Ui.Mono, Margin = new Thickness(0, 10, 0, 4) };
            var head = new Grid { ColumnDefinitions = new ColumnDefinitions(Cols), Margin = new Thickness(8, 0, 8, 2) };
            string[] hs = { "Rufzeichen", "Notiz", "Frequenz", "Band", "vor", "Quelle", "In RTTY" };
            for (int i = 0; i < hs.Length; i++)
            {
                var t = new TextBlock { Text = hs[i].ToUpperInvariant(), FontSize = 10, LetterSpacing = 1, Foreground = Ui.B(Ui.Dim), FontFamily = Ui.Mono, TextTrimming = TextTrimming.CharacterEllipsis };
                Grid.SetColumn(t, i); head.Children.Add(t);
            }
            var body = new StackPanel(); body.Children.Add(_rows); body.Children.Add(_empty);
            var scroll = new ScrollViewer { Content = body };

            var on = new CheckBox { Content = "DX-Alarm an (Leiste über dem Wasserfall, kein Ton)", IsChecked = s.DxAlertOn };
            var rbn = new CheckBox { Content = "Quelle: Reverse Beacon Network (Skimmer weltweit, nur RTTY-Meldungen)", IsChecked = s.DxAlertRbn };
            var list = new TextBox { Text = s.DxAlertList, AcceptsReturn = true, TextWrapping = TextWrapping.NoWrap, FontFamily = Ui.Mono, FontSize = 12, Height = 150, Watermark = "Noch keine Einträge. Beispiel:\n   3Y0K  Bouvet\n   VP8*  Falkland\n   DL0ABC  Clubstation" };
            _s = s;
            var hint = new TextBlock
            {
                Text = "Eine Station je Zeile: Rufzeichen, dahinter eine Notiz. Platzhalter: ? = ein Zeichen, * = beliebig viele (VP8*). Der Alarm erscheint, bis die Station auf diesem Band in RTTY in deinem Log steht.",
                FontSize = 11, Foreground = Ui.B(Ui.Dim), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4),
            };
            var save = new Button { Content = "Speichern", Padding = new Thickness(14, 4), Background = Ui.B(Ui.Amber), Foreground = Ui.B(Ui.OnAmber), FontWeight = FontWeight.SemiBold };
            var status = new TextBlock { FontSize = 11, Foreground = Ui.B(Ui.Ok), VerticalAlignment = VerticalAlignment.Center };
            save.Click += (_, _) =>
            {
                // aufgeräumt speichern: Großbuchstaben, keine doppelten Zeilen
                var a = new AwardAction { Stations = new List<AwardStation>() };
                a.SetListText(list.Text ?? "");
                list.Text = a.ListText();
                _s.DxAlertList = list.Text; _s.DxAlertOn = on.IsChecked == true; _s.DxAlertRbn = rbn.IsChecked == true;
                int n = a.Stations.Count;
                status.Text = n == 1 ? "Gespeichert: 1 Eintrag" : $"Gespeichert: {n} Einträge";
                Saved?.Invoke();
            };
            var saveRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 8, 0, 0) };
            saveRow.Children.Add(save); saveRow.Children.Add(status);

            var edit = new StackPanel { Spacing = 2 };
            edit.Children.Add(Cap("WUNSCHLISTE"));
            edit.Children.Add(hint); edit.Children.Add(list); edit.Children.Add(on); edit.Children.Add(rbn); edit.Children.Add(saveRow);
            var top = new StackPanel();
            top.Children.Add(Cap("GERADE GEMELDET")); top.Children.Add(head);
            var root = new DockPanel { Margin = new Thickness(14, 4, 14, 12) };
            DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(edit, Dock.Bottom);
            root.Children.Add(top); root.Children.Add(edit); root.Children.Add(scroll);
            Content = root;
            Show(new List<AwardRow>());
        }

        public void Show(List<AwardRow> rows)
        {
            _rows.Children.Clear();
            foreach (var r in rows) _rows.Children.Add(RowView(r));
            _empty.IsVisible = rows.Count == 0;
            _empty.Text = string.IsNullOrWhiteSpace(_s.DxAlertList) ? "Deine Wunschliste ist noch leer: unten Stationen eintragen und speichern."
                : "In den letzten 15 Minuten wurde keine Station der Wunschliste in RTTY gemeldet.";
        }

        private Control RowView(AwardRow r)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Cols) };
            string[] v = { r.Call, r.Country, r.Freq, r.Band, r.Age, r.Source, r.Today };
            for (int i = 0; i < v.Length; i++)
            {
                var t = new TextBlock
                {
                    Text = v[i], FontSize = 12, Foreground = r.State != 0 ? Ui.B(Ui.Dim) : i == 0 ? Ui.B(MainWindow.DxBlue) : Ui.B(Ui.Text), TextTrimming = TextTrimming.CharacterEllipsis,
                    FontFamily = i is 0 or 2 or 3 or 4 ? Ui.Mono : FontFamily.Default, FontWeight = i == 0 && r.State == 0 ? FontWeight.Bold : FontWeight.Normal, VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(t, i); g.Children.Add(t);
            }
            var c = MainWindow.DxBlue;
            var b = new Border { Child = g, Padding = new Thickness(8, 5), CornerRadius = new CornerRadius(5), Background = r.State == 0 ? new SolidColorBrush(Color.FromArgb(0x22, c.R, c.G, c.B)) : Ui.B(Ui.Btn2), Cursor = new Cursor(StandardCursorType.Hand) };
            ToolTip.SetTip(b, "Doppelklick: Frequenz einstellen und Rufzeichen übernehmen");
            b.DoubleTapped += (_, _) => RowChosen?.Invoke(r);
            return b;
        }
    }
}
