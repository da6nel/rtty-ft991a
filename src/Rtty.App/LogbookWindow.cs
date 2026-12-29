// RTTY · FT-991A Edition · DA6NEL — Logbuch-Fenster (aus CWKey FT-991A Edition 0.9.9): alle QSOs ansehen, bearbeiten,
// nachtragen, löschen, Upload-Status, Änderungen an QRZ.com und HRDLog weitergeben, vor dem Export prüfen
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Rtty.Logging;
using Rtty.Settings;

namespace Rtty.App
{
    public sealed partial class MainWindow
    {
        private LogbookWindow? _logbook;
        private Button? _bookBtn;
        private Avalonia.Controls.Shapes.Ellipse? _logDot;

        /// <summary>Logbuch-Fenster öffnen (oder nach vorn holen).</summary>
        private void OpenLogbook(string? call = null)
        {
            if (_logbook != null) { if (call != null) _logbook.Search(call); _logbook.Activate(); return; }
            _logbook = DimFor(new LogbookWindow(_s, MainLog.FilePath, () => { EnsureContest(); _ = DimFor(new ContestLogWindow(_s, _contest!)).ShowDialog(this); }, s => _text.AddInfo("· " + s)));
            _logbook.Closed += (_, _) => { _logbook = null; UpdateLogDot(); ReloadWorked(); };
            _logbook.Show(this);
            if (call != null) _logbook.Search(call);
        }

        /// <summary>Roter Punkt am Logbuch-Knopf, wenn ein Upload fehlgeschlagen ist.</summary>
        private void UpdateLogDot()
        {
            if (_logDot == null || _bookBtn == null) return;
            int n = 0;
            try { n = UploadState.Load(MainLog.FilePath).Failed(); } catch { }
            _logDot.IsVisible = n > 0;
            ToolTip.SetTip(_bookBtn, "Logbuch öffnen: alle QSOs ansehen, bearbeiten, exportieren" + (n > 0 ? $" · {n} fehlgeschlagene Uploads" : ""));
        }

        /// <summary>Nach dem Bearbeiten: „schon gearbeitet“ und die Rufzeichen der Kontextkorrektur aus der Datei neu laden.</summary>
        private void ReloadWorked()
        {
            Task.Run(MainLog.Calls).ContinueWith(t =>
            {
                if (t.Status != TaskStatus.RanToCompletion) return;
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    _logCalls = t.Result;
                    foreach (var c in t.Result) _st.Corrector.KnownCalls.Add(c);
                });
            });
        }

        /// <summary>Neues QSO an QRZ.com und HRDLog.net hochladen (falls eingerichtet), Status fürs Logbuch-Fenster merken.</summary>
        private async Task UploadQsoAsync(Qso q)
        {
            if (!_s.QrzOn && !_s.HrdLogOn) return;
            string rec = Adif.Record(q);
            long hz = q.FrequencyHz;
            string key = $"{q.Call.ToUpperInvariant()}|{q.StartUtc:yyyyMMdd}|{q.StartUtc:HHmmss}|{Adif.Band(hz)}";
            var state = UploadState.Load(MainLog.FilePath);
            var up = state.Get(key);
            string r = await LogSync.UploadRecordAsync(_s, up, rec);
            state.Save();
            UpdateLogDot();
            if (r.Length > 0) _text.AddInfo($"· {q.Call} online: {r}");
        }
    }

    /// <summary>Gibt Änderungen im Logbuch an die Online-Logbücher weiter.</summary>
    internal static class LogSync
    {
        private static string HrdCall(AppSettings s) => string.IsNullOrWhiteSpace(s.HrdLogCall) ? s.MyCall : s.HrdLogCall;

        /// <summary>Neues oder (bei <paramref name="old"/>) geändertes QSO hochladen. Gibt eine kurze Meldung zurück.</summary>
        public static async Task<string> UploadAsync(AppSettings s, UploadInfo up, LogEntry e, LogEntry? old)
        {
            var parts = new List<string>();
            string rec = e.Record();
            if (s.QrzOn)
            {
                try
                {
                    if (old != null && up.QrzId.Length > 0) await QrzLogbook.DeleteAsync(s.QrzApiKey, up.QrzId);
                    var (ok, msg) = await QrzLogbook.InsertAsync(s.QrzApiKey, rec, replace: true);
                    up.Qrz = ok ? "ok" : "fail"; up.QrzMsg = ok ? "" : QrzLogbook.QrzReason(msg);
                    if (ok && msg.StartsWith("LOGID ", StringComparison.Ordinal)) up.QrzId = msg[6..].Trim();
                    parts.Add("QRZ " + (ok ? "✓" : "✕"));
                }
                catch (Exception ex) { up.Qrz = "fail"; up.QrzMsg = ex.Message; parts.Add("QRZ ✕"); }
            }
            if (s.HrdLogOn)
            {
                try
                {
                    var (ok, msg) = await HrdLog.UploadAsync(HrdCall(s), s.HrdLogCode, rec);
                    up.Hrd = ok ? "ok" : "fail";
                    up.HrdMsg = ok ? (old != null && old.Key != e.Key ? Lang.T("vecchia voce da cancellare su HRDLog", "delete the old entry on HRDLog", "alten Eintrag auf HRDLog.net löschen") : "") : msg;
                    parts.Add("HRD " + (ok ? "✓" : "✕"));
                }
                catch (Exception ex) { up.Hrd = "fail"; up.HrdMsg = ex.Message; parts.Add("HRD ✕"); }
            }
            return string.Join(" · ", parts);
        }

        /// <summary>Frisch geloggtes QSO (ADIF-Datensatz) hochladen.</summary>
        public static async Task<string> UploadRecordAsync(AppSettings s, UploadInfo up, string rec)
        {
            var parts = new List<string>();
            if (s.QrzOn)
            {
                try
                {
                    var (ok, msg) = await QrzLogbook.InsertAsync(s.QrzApiKey, rec);
                    up.Qrz = ok ? "ok" : "fail"; up.QrzMsg = ok ? "" : QrzLogbook.QrzReason(msg);
                    if (ok && msg.StartsWith("LOGID ", StringComparison.Ordinal)) up.QrzId = msg[6..].Trim();
                    parts.Add("QRZ " + (ok ? "✓" : "✕ " + up.QrzMsg));
                }
                catch (Exception ex) { up.Qrz = "fail"; up.QrzMsg = ex.Message; parts.Add("QRZ ✕ " + ex.Message); }
            }
            if (s.HrdLogOn)
            {
                try
                {
                    var (ok, msg) = await HrdLog.UploadAsync(HrdCall(s), s.HrdLogCode, rec);
                    up.Hrd = ok ? "ok" : "fail"; up.HrdMsg = ok ? "" : msg;
                    parts.Add("HRDLog " + (ok ? "✓" : "✕ " + msg));
                }
                catch (Exception ex) { up.Hrd = "fail"; up.HrdMsg = ex.Message; parts.Add("HRDLog ✕ " + ex.Message); }
            }
            return string.Join(" · ", parts);
        }

        /// <summary>Gelöschtes QSO auch online löschen (HRDLog bietet das nicht an).</summary>
        public static async Task<string> DeleteAsync(AppSettings s, UploadInfo up, LogEntry e)
        {
            var parts = new List<string>();
            if (s.QrzOn && up.QrzId.Length > 0)
            {
                try { var (ok, _) = await QrzLogbook.DeleteAsync(s.QrzApiKey, up.QrzId); parts.Add("QRZ " + (ok ? "✓" : "✕")); } catch { parts.Add("QRZ ✕"); }
            }
            if (s.HrdLogOn && up.Hrd == "ok") parts.Add(Lang.T("HRDLog: cancellare a mano", "HRDLog: delete by hand", "HRDLog: bitte online löschen"));
            return string.Join(" · ", parts);
        }
    }

    /// <summary>
    /// Logbuch-Fenster: Tabelle aller QSOs der ADIF-Datei (neueste oben), Suche, Doppelklick bearbeitet eine Zeile, Upload-Status
    /// je Dienst, QSO nachtragen, löschen, Fehlgeschlagene erneut hochladen, „Prüfen und exportieren …“.
    /// </summary>
    public sealed class LogbookWindow : Window
    {
        private const string Cols = "62,52,110,52,84,46,46,*,*,70,150,58";
        private readonly AppSettings _s;
        private readonly string _file;
        private readonly Action<string> _log;
        private LogBook _book;
        private UploadState _up;
        private readonly StackPanel _rows = new();
        private readonly TextBox _search;
        /// <summary>Suchfeld füllen: nur passende QSOs zeigen.</summary>
        public void Search(string text) => _search.Text = text;
        private readonly ComboBox _bandFilter, _period;
        private readonly TextBlock _head = new() { FontSize = 16, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White };
        private readonly TextBlock _status = new() { FontSize = 11, Foreground = Ui.B(Ui.Dim), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _retry;
        private LogEntry? _editing, _confirmDelete;
        private bool _adding;

        public LogbookWindow(AppSettings s, string file, Action openContest, Action<string> log)
        {
            _s = s; _file = file; _log = log;
            _book = LogBook.Load(file);
            _up = UploadState.Load(file);
            Title = Lang.T("Log", "Logbook", "Logbuch");
            Width = 1240; Height = 680; MinWidth = 900; MinHeight = 420;
            FontSize = 12;
            Background = Ui.B(Ui.Bg);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var tabAll = new Button { Content = Lang.T("Generale", "General", "Allgemein"), Background = Ui.B(Ui.Primary), Foreground = Brushes.White, Padding = new Thickness(10, 3), FontWeight = FontWeight.SemiBold };
            var tabContest = new Button { Content = Lang.T("Contest …", "Contest …", "Contest …"), Padding = new Thickness(10, 3) };
            ToolTip.SetTip(tabContest, Lang.T("Apre il log del contest (modifica, Cabrillo)", "Opens the contest log (edit, Cabrillo)", "Öffnet das Contest-Logbuch (bearbeiten, Cabrillo)"));
            tabContest.Click += (_, _) => openContest();
            _search = new TextBox { Watermark = Lang.T("🔍 Nominativo, nome, QTH …", "🔍 Callsign, name, QTH …", "🔍 Rufzeichen, Name, QTH …"), Width = 210, MinHeight = 26, Padding = new Thickness(6, 2) };
            _search.TextChanged += (_, _) => Fill();
            var bands = new List<string> { Lang.T("Tutte le bande", "All bands", "Alle Bänder") };
            bands.AddRange(Rtty.Rig.BandPlan.Bands.Select(b => b.Name));
            _bandFilter = new ComboBox { ItemsSource = bands, SelectedIndex = 0, MinHeight = 26 };
            _bandFilter.SelectionChanged += (_, _) => Fill();
            _period = new ComboBox { ItemsSource = new[] { Lang.T("Sempre", "All time", "Gesamter Zeitraum"), Lang.T("Questo mese", "This month", "Dieser Monat"), Lang.T("Quest'anno", "This year", "Dieses Jahr"), Lang.T("Ultimi 7 giorni", "Last 7 days", "Letzte 7 Tage") }, SelectedIndex = 0, MinHeight = 26 };
            _period.SelectionChanged += (_, _) => Fill();
            var top = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            top.Children.AddRange(new Control[] { _head, tabAll, tabContest });
            var filters = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            filters.Children.AddRange(new Control[] { _search, _bandFilter, _period });
            var head = new DockPanel { Margin = new Thickness(16, 12, 16, 8) };
            DockPanel.SetDock(filters, Dock.Right);
            head.Children.Add(filters); head.Children.Add(top);

            var list = new ScrollViewer { Content = _rows, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
            var tableGrid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
            Grid.SetRow(list, 1);
            tableGrid.Children.Add(HeaderRow()); tableGrid.Children.Add(list);
            var table = new Border { Child = tableGrid, Background = Ui.B(Ui.Panel), BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), ClipToBounds = true, Margin = new Thickness(16, 0, 16, 0) };

            var add = new Button { Content = Lang.T("＋ Aggiungi QSO", "＋ Add QSO", "＋ QSO nachtragen"), Padding = new Thickness(10, 4) };
            add.Click += (_, _) => { _adding = true; _editing = null; _confirmDelete = null; Fill(); };
            _retry = new Button { Padding = new Thickness(10, 4) };
            _retry.Click += async (_, _) => await RetryFailedAsync();
            var check = new Button { Content = Lang.T("Controlla ed esporta …", "Check and export …", "Prüfen und exportieren …"), Background = Ui.B(Ui.Primary), Foreground = Brushes.White, Padding = new Thickness(12, 4) };
            check.Click += async (_, _) => await new ExportCheckWindow(_s, Visible(), _file, this).ShowDialog(this);
            var leftButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            leftButtons.Children.AddRange(new Control[] { add, _retry, _status });
            var foot = new DockPanel { Margin = new Thickness(16, 10, 16, 6) };
            DockPanel.SetDock(check, Dock.Right);
            foot.Children.Add(check); foot.Children.Add(leftButtons);
            var legend = new TextBlock
            {
                Text = Lang.T("✓ caricato · ↻ modifica in invio · ✕ fallito (il mouse mostra il motivo) · – non attivo. Doppio clic: modifica la riga. Le modifiche vanno nel file (copia .bak) e ai log online.",
                    "✓ uploaded · ↻ change being sent · ✕ failed (hover for the reason) · – not set up. Double-click: edit the row. Changes go to the file (.bak copy) and to the online logs.",
                    "✓ hochgeladen · ↻ Änderung wird übertragen · ✕ fehlgeschlagen (Maus darüber zeigt den Grund) · – nicht eingerichtet. Doppelklick: Zeile bearbeiten. Änderungen gehen in die Datei (Sicherung .bak) und an die Online-Logbücher."),
                FontSize = 11, Foreground = Ui.B(Ui.Dim), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 0, 16, 10),
            };
            var root = new DockPanel();
            DockPanel.SetDock(head, Dock.Top);
            DockPanel.SetDock(legend, Dock.Bottom);
            DockPanel.SetDock(foot, Dock.Bottom);
            root.Children.Add(head); root.Children.Add(legend); root.Children.Add(foot); root.Children.Add(table);
            Content = root;
            KeyDown += (_, e) => { if (e.Key == Key.Escape && (_editing != null || _adding)) { _editing = null; _adding = false; Fill(); e.Handled = true; } };
            Fill();
        }

        private Grid HeaderRow()
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Cols), Margin = new Thickness(12, 8, 12, 6) };
            string[] v = { Lang.T("DATA", "DATE", "DATUM"), "UTC", Lang.T("NOMINATIVO", "CALLSIGN", "RUFZEICHEN"), "BAND", "kHz", "RST S", "RST E", Lang.T("NOME", "NAME", "NAME"), "QTH", "LOCATOR", Lang.T("CARICATO", "UPLOADED", "HOCHGELADEN") };
            for (int i = 0; i < v.Length; i++)
            {
                var tb = new TextBlock { Text = v[i], FontSize = 10, Foreground = Ui.B(Ui.Dim) };
                Grid.SetColumn(tb, i);
                g.Children.Add(tb);
            }
            return g;
        }

        /// <summary>Die QSOs nach Suche, Band und Zeitraum, neueste zuerst.</summary>
        public List<LogEntry> Visible()
        {
            string q = (_search.Text ?? "").Trim();
            string band = _bandFilter.SelectedIndex > 0 ? (_bandFilter.SelectedItem as string ?? "").Replace(" ", "") : "";
            DateTime from = _period.SelectedIndex switch
            {
                1 => new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc),
                2 => new DateTime(DateTime.UtcNow.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                3 => DateTime.UtcNow.AddDays(-7),
                _ => DateTime.MinValue,
            };
            return _book.Entries
                .Where(e => (band.Length == 0 || string.Equals(e.Band, band, StringComparison.OrdinalIgnoreCase))
                    && (from == DateTime.MinValue || e.Utc >= from)
                    && (q.Length == 0 || e.Call.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || e.Qth.Contains(q, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(e => e.Utc).ToList();
        }

        public void EditFromCheck(LogEntry e) { _editing = e; _adding = false; _confirmDelete = null; Fill(); Activate(); }

        private static Border Chip(string label, string state, string msg)
        {
            (IBrush fg, IBrush bg, string mark) = state switch
            {
                "ok" => (new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50)), new SolidColorBrush(Color.FromArgb(0x26, 0x3F, 0xB9, 0x50)), "✓"),
                "fail" => (new SolidColorBrush(Color.FromRgb(0xF8, 0x51, 0x49)), new SolidColorBrush(Color.FromArgb(0x26, 0xF8, 0x51, 0x49)), "✕"),
                "pending" => (new SolidColorBrush(Color.FromRgb(0xE3, 0xB3, 0x41)), new SolidColorBrush(Color.FromArgb(0x26, 0xD2, 0x99, 0x22)), "↻"),
                _ => (Ui.B(Ui.Dim), Ui.B(Ui.ButtonBg), "–"),
            };
            var b = new Border { Child = new TextBlock { Text = $"{label} {mark}", FontSize = 9, FontWeight = FontWeight.Bold, Foreground = fg }, Background = bg, CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 1), Margin = new Thickness(0, 0, 3, 0) };
            if (msg.Length > 0) ToolTip.SetTip(b, msg);
            return b;
        }

        private static Button IconButton(string path, IBrush color, string tip)
        {
            var b = new Button
            {
                Content = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(path), Stroke = color, StrokeThickness = 2, Width = 12, Height = 12, Stretch = Stretch.Uniform },
                Padding = new Thickness(5, 3), MinHeight = 0, Background = Brushes.Transparent, BorderBrush = Ui.B(Ui.Border2), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
            };
            ToolTip.SetTip(b, tip);
            return b;
        }

        private Control ViewRow(LogEntry e)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Cols), Margin = new Thickness(12, 4, 12, 4), Background = Brushes.Transparent };
            var u = e.Utc;
            string[] v =
            {
                u == DateTime.MinValue ? "" : u.ToString("dd.MM.yy", CultureInfo.InvariantCulture), u == DateTime.MinValue ? "" : u.ToString("HH:mm", CultureInfo.InvariantCulture),
                e.Call, e.Band, e.FreqHz > 0 ? (e.FreqHz / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) : "", e.RstSent, e.RstRcvd, e.Name, e.Qth, e.Locator,
            };
            for (int i = 0; i < v.Length; i++)
            {
                var tb = new TextBlock
                {
                    Text = v[i], FontFamily = i is 7 or 8 ? FontFamily.Default : Ui.Mono, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
                    Foreground = i == 2 ? Brushes.White : i <= 1 ? Ui.B(Ui.Dim) : Ui.B(Ui.Text), FontWeight = i == 2 ? FontWeight.Bold : FontWeight.Normal,
                    Margin = new Thickness(0, 0, 6, 0),
                };
                if (i == 6 && v[i].Length == 0) { tb.Text = "—"; tb.Foreground = new SolidColorBrush(Color.FromRgb(0xE3, 0xB3, 0x41)); }
                Grid.SetColumn(tb, i);
                g.Children.Add(tb);
            }
            var info = _up.Has(e.Key) ? _up.Get(e.Key) : new UploadInfo();
            var chips = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            chips.Children.Add(Chip("QRZ", _s.QrzOn || info.Qrz.Length > 0 ? info.Qrz : "", info.QrzMsg));
            chips.Children.Add(Chip("HRD", _s.HrdLogOn || info.Hrd.Length > 0 ? info.Hrd : "", info.HrdMsg));
            Grid.SetColumn(chips, 10);
            g.Children.Add(chips);
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Right };
            if (ReferenceEquals(_confirmDelete, e))
            {
                var yes = new Button { Content = Lang.T("Cancella", "Delete", "Löschen"), FontSize = 11, Padding = new Thickness(6, 1), MinHeight = 0, Background = Ui.B(Ui.BadFill), Foreground = Brushes.White };
                var no = new Button { Content = "✕", FontSize = 11, Padding = new Thickness(6, 1), MinHeight = 0 };
                yes.Click += async (_, _) => { _confirmDelete = null; await DeleteAsync(e); };
                no.Click += (_, _) => { _confirmDelete = null; Fill(); };
                actions.Children.AddRange(new Control[] { yes, no });
            }
            else
            {
                var edit = IconButton("M4 20h4L19 9l-4-4L4 16z", Ui.B(Ui.Dim), Lang.T("Modifica", "Edit", "Bearbeiten"));
                var del = IconButton("M4 7h16M10 11v6M14 11v6M5 7l1 13h12l1-13M9 7V4h6v3", Ui.B(Ui.Bad), Lang.T("Cancella", "Delete", "Löschen"));
                edit.Click += (_, _) => { _editing = e; _adding = false; _confirmDelete = null; Fill(); };
                del.Click += (_, _) => { _confirmDelete = e; _editing = null; Fill(); };
                actions.Children.AddRange(new Control[] { edit, del });
            }
            Grid.SetColumn(actions, 11);
            g.Children.Add(actions);
            g.DoubleTapped += (_, _) => { _editing = e; _adding = false; _confirmDelete = null; Fill(); };
            return new Border { Child = g, BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(0, 0, 0, 1) };
        }

        /// <summary>Zeile zum Bearbeiten (oder für ein neues QSO): Enter speichert, Esc verwirft.</summary>
        private Control EditRow(LogEntry? e)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions(Cols), Margin = new Thickness(8, 4, 12, 4) };
            TextBox Box(string v, int col, bool mono = true)
            {
                var t = new TextBox { Text = v, FontFamily = mono ? Ui.Mono : FontFamily.Default, FontSize = 12, MinHeight = 24, Padding = new Thickness(4, 1), Margin = new Thickness(0, 0, 4, 0) };
                Grid.SetColumn(t, col);
                g.Children.Add(t);
                return t;
            }
            var now = DateTime.UtcNow;
            var u = e?.Utc ?? now;
            if (u == DateTime.MinValue) u = now;
            var date = Box(u.ToString("dd.MM.yy", CultureInfo.InvariantCulture), 0);
            var time = Box(u.ToString("HH:mm", CultureInfo.InvariantCulture), 1);
            var call = Box(e?.Call ?? "", 2);
            var band = Box(e?.Band ?? "", 3);
            var khz = Box(e != null && e.FreqHz > 0 ? (e.FreqHz / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) : "", 4);
            var rs = Box(e?.RstSent ?? "599", 5);
            var rr = Box(e?.RstRcvd ?? "599", 6);
            var name = Box(e?.Name ?? "", 7, false);
            var qth = Box(e?.Qth ?? "", 8, false);
            var loc = Box(e?.Locator ?? "", 9);
            ToolTip.SetTip(band, Lang.T("Si ricava dalla frequenza, se c'è", "Derived from the frequency if given", "Ergibt sich aus der Frequenz, falls angegeben"));
            var ok = new Button { Content = "✓", FontSize = 11, Padding = new Thickness(7, 1), MinHeight = 0, Background = Ui.B(Ui.Log), Foreground = Brushes.White };
            var cancel = new Button { Content = "✕", FontSize = 11, Padding = new Thickness(7, 1), MinHeight = 0 };
            ToolTip.SetTip(ok, Lang.T("Salva (Invio) e aggiorna i log online", "Save (Enter) and update the online logs", "Speichern (Enter), danach auch online ändern"));
            async void Apply()
            {
                var n = e?.Clone() ?? new LogEntry();
                var utc = u;
                if (DateTime.TryParseExact((date.Text ?? "").Trim(), new[] { "dd.MM.yy", "dd.MM.yyyy", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var d)) utc = d.Date + utc.TimeOfDay;
                if (TimeSpan.TryParseExact((time.Text ?? "").Trim(), new[] { @"hh\:mm", @"h\:mm", "hhmm" }, CultureInfo.InvariantCulture, out var ts)) utc = utc.Date + ts;
                n.Utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
                n.Call = call.Text ?? "";
                if (double.TryParse((khz.Text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double k) && k > 0) n.FreqHz = (long)Math.Round(k * 1000);
                else if ((band.Text ?? "").Trim().Length > 0) n.Band = (band.Text ?? "").Trim().ToLowerInvariant().Replace(" ", "");
                n.RstSent = (rs.Text ?? "").Trim().ToUpperInvariant();
                n.RstRcvd = (rr.Text ?? "").Trim().ToUpperInvariant();
                n.Name = (name.Text ?? "").Trim();
                n.Qth = (qth.Text ?? "").Trim();
                n.Locator = loc.Text ?? "";
                if (n.Mode.Length == 0) n.Set("MODE", "RTTY");
                if (n.Get("STATION_CALLSIGN").Length == 0 && _s.MyCall.Length > 0) { n.Set("STATION_CALLSIGN", _s.MyCall.ToUpperInvariant()); n.Set("OPERATOR", _s.MyCall.ToUpperInvariant()); }
                if (n.Call.Length < 3) { _status.Text = Lang.T("Manca il nominativo", "Callsign missing", "Rufzeichen fehlt"); return; }
                _editing = null; _adding = false;
                await SaveAsync(e, n);
            }
            ok.Click += (_, _) => Apply();
            cancel.Click += (_, _) => { _editing = null; _adding = false; Fill(); };
            foreach (var t in new[] { date, time, call, band, khz, rs, rr, name, qth, loc })
                t.KeyDown += (_, ev) => { if (ev.Key == Key.Enter) { Apply(); ev.Handled = true; } };
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            actions.Children.AddRange(new Control[] { ok, cancel });
            Grid.SetColumn(actions, 11);
            g.Children.Add(actions);
            Avalonia.Threading.Dispatcher.UIThread.Post(() => call.Focus());
            return new Border { Child = g, Background = new SolidColorBrush(Color.FromRgb(0x0D, 0x22, 0x40)), BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(0, 0, 0, 1) };
        }

        private async Task SaveAsync(LogEntry? old, LogEntry now)
        {
            try
            {
                if (old != null) { int i = _book.Entries.IndexOf(old); if (i >= 0) _book.Entries[i] = now; else _book.Entries.Add(now); }
                else _book.Entries.Add(now);
                _book.Save();
                if (old != null) _up.Move(old.Key, now.Key);
                var up = _up.Get(now.Key);
                bool any = _s.QrzOn || _s.HrdLogOn;
                if (any)
                {
                    if (_s.QrzOn) up.Qrz = "pending";
                    if (_s.HrdLogOn) up.Hrd = "pending";
                    Fill();
                    string r = await LogSync.UploadAsync(_s, up, now, old);
                    _status.Text = Lang.T($"{now.Call} salvato · {r}", $"{now.Call} saved · {r}", $"{now.Call} gespeichert · {r}");
                    _log($"Logbuch: {now.Call} {(old == null ? "nachgetragen" : "geändert")} · {r}");
                }
                else _status.Text = Lang.T($"{now.Call} salvato", $"{now.Call} saved", $"{now.Call} gespeichert");
                _up.Save();
            }
            catch (Exception ex) { _status.Text = Lang.T("Errore: ", "Error: ", "Fehler: ") + ex.Message; }
            Fill();
        }

        private async Task DeleteAsync(LogEntry e)
        {
            try
            {
                _book.Entries.Remove(e);
                _book.Save();
                string r = "";
                if (_up.Has(e.Key)) { r = await LogSync.DeleteAsync(_s, _up.Get(e.Key), e); _up.Remove(e.Key); _up.Save(); }
                _status.Text = Lang.T($"{e.Call} cancellato", $"{e.Call} deleted", $"{e.Call} gelöscht") + (r.Length > 0 ? " · " + r : "");
                _log($"Logbuch: {e.Call} gelöscht {r}");
            }
            catch (Exception ex) { _status.Text = Lang.T("Errore: ", "Error: ", "Fehler: ") + ex.Message; }
            Fill();
        }

        private async Task RetryFailedAsync()
        {
            var failed = _book.Entries.Where(e => _up.Has(e.Key) && _up.Get(e.Key) is var u && (u.Qrz == "fail" || u.Hrd == "fail")).ToList();
            int done = 0;
            foreach (var e in failed)
            {
                var u = _up.Get(e.Key);
                // nur die Dienste erneut, die fehlgeschlagen sind
                var s2 = new AppSettings
                {
                    QrzOn = _s.QrzOn && u.Qrz == "fail", QrzApiKey = _s.QrzApiKey,
                    MyCall = _s.MyCall,
                    HrdLogOn = _s.HrdLogOn && u.Hrd == "fail", HrdLogCall = _s.HrdLogCall, HrdLogCode = _s.HrdLogCode,
                };
                await LogSync.UploadAsync(s2, u, e, null);
                done++;
                _status.Text = Lang.T($"Ricarico {done}/{failed.Count} …", $"Retrying {done}/{failed.Count} …", $"Lade erneut hoch {done}/{failed.Count} …");
            }
            _up.Save();
            Fill();
        }

        /// <summary>Datei neu einlesen (nach einem neuen QSO im Hauptfenster).</summary>
        public void Reload()
        {
            try { _book = LogBook.Load(_file); _up = UploadState.Load(_file); } catch { }
            if (_editing == null && !_adding) Fill();
        }

        public void Fill()
        {
            var vis = Visible();
            _head.Text = Lang.T($"Log · {_book.Entries.Count} QSO", $"Logbook · {_book.Entries.Count} QSOs", $"Logbuch · {_book.Entries.Count} QSOs");
            _rows.Children.Clear();
            if (_adding) _rows.Children.Add(EditRow(null));
            foreach (var e in vis.Take(1000))
                _rows.Children.Add(_editing != null && ReferenceEquals(_editing, e) ? EditRow(e) : ViewRow(e));
            if (vis.Count > 1000) _rows.Children.Add(new TextBlock { Text = Lang.T($"… altri {vis.Count - 1000} (usa la ricerca)", $"… {vis.Count - 1000} more (use the search)", $"… {vis.Count - 1000} weitere (Suche benutzen)"), Foreground = Ui.B(Ui.Dim), Margin = new Thickness(12, 6) });
            int failed = _book.Entries.Count(e => _up.Has(e.Key) && _up.Get(e.Key) is var u && (u.Qrz == "fail" || u.Hrd == "fail"));
            _retry.Content = Lang.T($"↻ Ricarica i falliti ({failed})", $"↻ Retry failed uploads ({failed})", $"↻ Fehlgeschlagene erneut hochladen ({failed})");
            _retry.IsEnabled = failed > 0;
            if (_status.Text is null or "") _status.Text = _file;
        }
    }

    /// <summary>„Export prüfen“: Hinweise zu den QSOs, Zeitraum und Format, dann Export als ADIF oder CSV.</summary>
    public sealed class ExportCheckWindow : Window
    {
        public ExportCheckWindow(AppSettings s, List<LogEntry> entries, string file, LogbookWindow owner)
        {
            Title = Lang.T("Controllo prima dell'esportazione", "Check before export", "Export prüfen");
            Width = 560; Height = 560; MinHeight = 360;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Ui.B(Ui.Bg);
            FontSize = 12;
            var issues = LogCheck.Run(entries, s.LicenseClass);
            int bad = issues.Select(i => i.Entry).Distinct().Count();
            var sum = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            sum.Children.Add(new TextBlock { Text = Lang.T($"✓ {entries.Count - bad} a posto", $"✓ {entries.Count - bad} fine", $"✓ {entries.Count - bad} in Ordnung"), Foreground = new SolidColorBrush(Color.FromRgb(0x3F, 0xB9, 0x50)), FontWeight = FontWeight.Bold });
            sum.Children.Add(new TextBlock { Text = Lang.T($"{issues.Count} avvisi", $"{issues.Count} notes", $"{issues.Count} Hinweise"), Foreground = issues.Count > 0 ? new SolidColorBrush(Color.FromRgb(0xE3, 0xB3, 0x41)) : Ui.B(Ui.Dim), FontWeight = FontWeight.Bold });
            sum.Children.Add(new TextBlock { Text = Lang.T($"{entries.Count} QSO nella vista attuale", $"{entries.Count} QSOs in the current view", $"{entries.Count} QSOs in der aktuellen Ansicht (Suche, Band, Zeitraum)"), Foreground = Ui.B(Ui.Dim) });
            var list = new StackPanel { Spacing = 6 };
            foreach (var i in issues.Take(200))
            {
                var dot = new TextBlock { Text = "●", Foreground = i.Severe ? new SolidColorBrush(Color.FromRgb(0xF8, 0x51, 0x49)) : new SolidColorBrush(Color.FromRgb(0xE3, 0xB3, 0x41)), Margin = new Thickness(0, 0, 8, 0) };
                var txt = new StackPanel();
                txt.Children.Add(new TextBlock { Text = $"{i.Entry.Call} · {i.Entry.Utc:dd.MM. HH:mm} · {i.Entry.Band}", FontFamily = Ui.Mono, FontWeight = FontWeight.Bold, Foreground = Brushes.White });
                txt.Children.Add(new TextBlock { Text = i.Text, FontSize = 11, Foreground = Ui.B(Ui.Dim) });
                var edit = new Button { Content = Lang.T("Modifica", "Edit", "Bearbeiten"), FontSize = 11, Padding = new Thickness(8, 2), MinHeight = 0, VerticalAlignment = VerticalAlignment.Center };
                var entry = i.Entry;
                edit.Click += (_, _) => { owner.EditFromCheck(entry); Close(); };
                var row = new DockPanel();
                DockPanel.SetDock(dot, Dock.Left); DockPanel.SetDock(edit, Dock.Right);
                row.Children.Add(dot); row.Children.Add(edit); row.Children.Add(txt);
                list.Children.Add(new Border { Child = row, Background = Ui.B(Ui.Panel), BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 6) });
            }
            if (issues.Count == 0) list.Children.Add(new TextBlock { Text = Lang.T("Nessun avviso: tutto pronto per l'esportazione.", "No notes: ready to export.", "Keine Hinweise: alles bereit für den Export."), Foreground = Ui.B(Ui.Text) });
            var fmt = new ComboBox { ItemsSource = new[] { "ADIF (.adi)", "CSV (.csv)" }, SelectedIndex = 0 };
            var status = new TextBlock { FontSize = 11, Foreground = Ui.B(Ui.Dim), TextWrapping = TextWrapping.Wrap };
            var export = new Button { Content = issues.Count > 0 ? Lang.T("Esporta comunque", "Export anyway", "Trotzdem exportieren") : Lang.T("Esporta", "Export", "Exportieren"), Background = Ui.B(Ui.Log), Foreground = Brushes.White, Padding = new Thickness(12, 5) };
            var back = new Button { Content = Lang.T("Indietro", "Back", "Zurück"), Padding = new Thickness(12, 5) };
            back.Click += (_, _) => Close();
            string Suggested(bool csv) => $"{s.MyCall.ToUpperInvariant().Replace('/', '_')}_{DateTime.Now:yyyy-MM-dd}.{(csv ? "csv" : "adi")}";
            byte[] Data(bool csv, List<LogEntry> ordered) => csv ? new UTF8Encoding(true).GetBytes(LogBook.ToCsv(ordered)) : new UTF8Encoding(false).GetBytes(LogBook.ToAdif(ordered));
            string folder = (s.AdifExportFolder ?? "").Trim();
            // „Exportieren“: direkt in den Export-Ordner aus den Einstellungen (falls eingestellt), sonst Datei frei wählen
            var saveAs = new Button { Content = Lang.T("Salva come …", "Save as …", "Speichern unter …"), Padding = new Thickness(12, 5) };
            ToolTip.SetTip(saveAs, "Ort und Dateiname frei wählen");
            async Task SaveAs()
            {
                bool csv = fmt.SelectedIndex == 1;
                try
                {
                    var opt = new FilePickerSaveOptions
                    {
                        Title = csv ? "CSV exportieren" : "ADIF exportieren",
                        SuggestedFileName = Suggested(csv),
                        DefaultExtension = csv ? "csv" : "adi",
                        FileTypeChoices = new[] { new FilePickerFileType(csv ? "CSV" : "ADIF") { Patterns = new[] { csv ? "*.csv" : "*.adi" } } },
                    };
                    if (folder.Length > 0 && System.IO.Directory.Exists(folder))
                        opt.SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(folder);
                    var f = await StorageProvider.SaveFilePickerAsync(opt);
                    if (f == null) return;
                    await using var st = await f.OpenWriteAsync();
                    if (st.CanSeek) st.SetLength(0);
                    var ordered = entries.OrderBy(e => e.Utc).ToList();
                    await st.WriteAsync(Data(csv, ordered));
                    status.Text = $"Gespeichert: {f.Path.LocalPath} ({ordered.Count} QSOs)";
                }
                catch (Exception ex) { status.Text = "Fehler: " + ex.Message; }
            }
            saveAs.Click += async (_, _) => await SaveAs();
            export.Click += async (_, _) =>
            {
                if (folder.Length == 0) { await SaveAs(); return; }
                bool csv = fmt.SelectedIndex == 1;
                try
                {
                    System.IO.Directory.CreateDirectory(folder);
                    string path = System.IO.Path.Combine(folder, Suggested(csv));
                    var ordered = entries.OrderBy(e => e.Utc).ToList();
                    await System.IO.File.WriteAllBytesAsync(path, Data(csv, ordered));
                    status.Text = $"Gespeichert: {path} ({ordered.Count} QSOs)";
                }
                catch (Exception ex) { status.Text = "Fehler: " + ex.Message; }
            };
            ToolTip.SetTip(export, folder.Length > 0 ? "Speichert in den Export-Ordner: " + folder : "Kein Export-Ordner eingestellt (Einstellungen → Logbuch): Ort frei wählen");
            var hint = new TextBlock
            {
                Text = Lang.T("Si controllano: nominativi incerti, RST mancanti, doppi in 10 minuti, frequenza fuori banda, frequenza fuori dalla tua licenza.",
                    "Checked: uncertain callsigns, missing RST, duplicates within 10 minutes, frequency off the band, frequency outside your licence.",
                    "Geprüft wird: unsichere Rufzeichen, fehlende RST, Doppel-QSOs innerhalb 10 Minuten, Frequenz passt nicht zum Band, Frequenz außerhalb deiner Lizenz."),
                FontSize = 11, Foreground = Ui.B(Ui.Dim), TextWrapping = TextWrapping.Wrap,
            };
            var fmtRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            fmtRow.Children.Add(new TextBlock { Text = Lang.T("Formato", "Format", "Format"), Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center });
            fmtRow.Children.Add(fmt);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
            btns.Children.AddRange(new Control[] { back, saveAs, export });
            var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(16, 8, 16, 14) };
            bottom.Children.AddRange(new Control[] { hint, fmtRow, status, btns });
            var root = new DockPanel();
            var top = new Border { Child = sum, Margin = new Thickness(16, 14, 16, 8) };
            DockPanel.SetDock(top, Dock.Top);
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(top); root.Children.Add(bottom);
            root.Children.Add(new ScrollViewer { Content = list, Margin = new Thickness(16, 0) });
            Content = root;
        }
    }
}
