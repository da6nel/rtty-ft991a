// RTTY · FT-991A Edition · DA6NEL — Hauptfenster (Entwurf Variante A)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Rtty.App.Controls;
using Rtty.Decoding;
using Rtty.Logging;
using Rtty.Rig;
using Rtty.Settings;

namespace Rtty.App
{
    public sealed partial class MainWindow : Window
    {
        private AppSettings _s;
        private readonly Station _st;
        private readonly DispatcherTimer _timer;
        private DateTime _qsoStart = DateTime.UtcNow;

        // Kopf
        private readonly TextBlock _vfoLabel = Ui.Label("VFO A");
        private readonly TextBlock _markRf = new() { FontFamily = Ui.Mono, FontSize = 11, Foreground = Ui.B(Ui.Dim) };
        private readonly TextBlock _band = Ui.MonoText("—", 17, true);
        private readonly TextBlock _rttyZone = new() { FontSize = 11, Foreground = Ui.B(Ui.Dim), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) };
        private readonly Border _rttySeg = new() { Height = 7, CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, IsVisible = false };
        private readonly Border _bandBar = new() { Height = 7, CornerRadius = new CornerRadius(4), Background = Ui.B(Color.Parse("#1B2029")) };
        private readonly Border _bandPos = new() { Width = 2, Height = 13, Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBlock _lic = new() { FontSize = 11, FontWeight = FontWeight.Bold, Padding = new Thickness(7, 2) };
        private readonly Border _licBox = new() { CornerRadius = new CornerRadius(5) };
        private readonly TextBlock _licW = new() { FontSize = 11, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center };
        private readonly Dictionary<string, TextBlock> _info = new();
        private readonly Dictionary<string, TextBlock> _infoUnit = new();
        private readonly TextBlock _utc = new() { FontFamily = Ui.MonoLight, FontSize = 23 };
        private readonly TextBlock _local = new() { FontSize = 11, Foreground = Ui.B(Ui.Dim) };
        private readonly Button _connect = Ui.Plain("Verbinden");
        private readonly TextBlock _status = new() { FontSize = 11, Foreground = Ui.B(Ui.Dim), TextTrimming = TextTrimming.CharacterEllipsis };

        // Geräteleiste
        private readonly Button _bAfc = Ui.Btn("AFC"), _bRev = Ui.Btn("REV"), _bUos = Ui.Btn("UOS"), _bKi = Ui.Btn("KI");
        private readonly Button _bFilter = Ui.Btn("FILTER"), _bNb = Ui.Btn("NB"), _bDnr = Ui.Btn("DNR"), _bNotch = Ui.Btn("NOTCH"),
            _bAtt = Ui.Btn("ATT"), _bAmp = Ui.Btn("IPO"), _bTune = Ui.Btn("⚡ TUNE");
        private readonly Slider _power = new() { Minimum = 5, Maximum = 100, Width = 110, Value = 50, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _powerText = Ui.MonoText("50 W", 14, true);
        private readonly TextBlock _meters = new() { FontFamily = Ui.Mono, FontSize = 12, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center };
        private bool _powerByUser;

        // Mitte
        private readonly WaterfallView _water = new();
        private readonly TuneView _tune = new() { Width = 180, Height = 180 };
        private readonly TextBlock _tuneState = new() { FontSize = 12, FontWeight = FontWeight.SemiBold };
        private readonly TextBlock _tuneHz = Ui.MonoText("", 14);

        // unten
        private readonly DecodeView _text = new();
        private readonly CompareView _compare = new() { Height = 72 };
        private readonly Button _bCompare = Ui.Btn("Vergleich");
        private readonly Button _bCluster = Ui.Btn("Cluster");
        private Rtty.Spots.ClusterClient? _cluster;
        private readonly Button _bRecord = Ui.Btn("● Rec");
        private static readonly IBrush RecRed = Brushes.IndianRed;
        private readonly WrapPanel _calls = new() { Orientation = Orientation.Horizontal };
        private readonly TextBlock _qCall = Ui.MonoText("—", 29, true);
        private readonly TextBlock _qBadge = new() { FontSize = 12, FontWeight = FontWeight.SemiBold, Padding = new Thickness(10, 4) };
        private readonly Border _qBadgeBox = new() { CornerRadius = new CornerRadius(11) };
        private readonly TextBox _rstS = Ui.Input("599"), _rstR = Ui.Input("599"), _name = Ui.Input(), _qth = Ui.Input();
        private readonly TextBox _input = Ui.Input("", "Text zum Senden (Enter) – F1…F8 Makros, Esc Stopp");
        private readonly TextBox _call = Ui.Input("", "Rufzeichen");
        private readonly Button _logBtn = Ui.Btn("Log QSO");
        private readonly Button _stopBtn = Ui.Btn("STOP");
        private readonly Border _onAir = new() { CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 4), IsVisible = false };
        private HashSet<string> _logCalls = new();

        public MainWindow(AppSettings s)
        {
            _s = s;
            Title = "RTTY · FT-991A Edition · DA6NEL – Version " + typeof(MainWindow).Assembly.GetName().Version?.ToString(3) + (IsTest ? " · Testversion" : "");
            Width = 1400; Height = 880; MinWidth = 1100; MinHeight = 720;
            Background = Ui.B(Ui.Bg);
            FontFamily = Ui.Sans;
            try
            {
                using var ico = typeof(MainWindow).Assembly.GetManifestResourceStream("Rtty.icon.png");
                if (ico != null) Icon = new WindowIcon(ico);
            }
            catch { }

            _st = new Station(s);
            _st.Log += line => Dispatcher.UIThread.Post(() => OnLog(line));
            _st.Raw += (d, list) => { if (d == DecoderId.A) _water.AddChars(list); };
            _st.Voted += v => _compare.Add(v);
            _st.Shown += sh => { _text.AddShown(sh); UpdateCallChips(); string t = new string(sh.Select(c => c.C).ToArray()); CqHeardText(t); AutoFill(t); AwardHeardText(t); DxHeardText(t); };
            _st.Sent += t => _text.AddSent(t);
            _st.TxChanged += on => Dispatcher.UIThread.Post(() => OnTx(on));
            MainLog.Custom = s.LogFile;
            _logCalls = MainLog.Calls();
            foreach (var c in _logCalls) _st.Corrector.KnownCalls.Add(c);

            RestoreBounds();
            Content = Build();
            ApplyLooks();
            ApplyToggles();
            StartCluster();
            RefreshMacros();

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _timer.Tick += (_, _) => Tick();
            _timer.Start();
            Opened += (_, _) =>
            {
                _st.Start(_s);
                _st.Rig.StateChanged += () => Dispatcher.UIThread.Post(UpdateRig);
                string ver;
                try { ver = Native.RttyEngine.Version; }
                catch (Exception ex) { ver = "FEHLT – rttyeng.dll nicht gefunden oder nicht ladbar (" + ex.GetType().Name + ")"; Program.LogToFile("Decoder: " + ex); }
                _text.AddInfo($"RTTY · FT-991A Edition · DA6NEL – Version {typeof(MainWindow).Assembly.GetName().Version?.ToString(3)} · auf Basis von IonoTTY (OK2ZAW), bearbeitet von DA6NEL. Decoder: {ver}");
                if (string.IsNullOrWhiteSpace(_s.MyCall)) _text.AddInfo("· Bitte zuerst dein Rufzeichen eintragen: ⚙ › Station. Bis dahin sind Senden, DX-Cluster und RBN aus.");
                UpdateRig();
                RestoreState();
                _input.Focus();
            };
            Closing += (_, _) =>
            {
                _timer.Stop();
                // Läuft noch ein zweites Fenster (z. B. eine ältere Version) und hat die Einstellungen gespeichert, nicht mit
                // den Werten dieses Fensters überschreiben (sonst gingen die zuletzt gewählten Einstellungen verloren)
                if (AppSettings.ChangedElsewhere()) Program.LogToFile("Einstellungen beim Schließen nicht gespeichert: inzwischen von einem anderen Fenster geändert");
                else try { StoreBounds(); _s.Save(); } catch (Exception ex) { Program.LogToFile("Einstellungen speichern: " + ex.Message); }
                _cluster?.Dispose(); _rbn?.Dispose(); _st.Dispose();
            };
            KeyDown += OnKey;
        }

        // ================================================================ Aufbau

        private Control Build()
        {
            var root = new Grid { Margin = new Thickness(8), RowDefinitions = new RowDefinitions("120,8,44,Auto,*,8,Auto,42,8,40") };
            Add(root, BuildHeader(), 0);
            Add(root, BuildRigBar(), 2);
            // Alarmleiste einer Aktion (z. B. WWA) über dem Wasserfall, darunter der übliche Abstand
            Add(root, new StackPanel { Children = { BuildAwardBar(), BuildDxBar(), new Border { Height = 8 } } }, 3);
            // Wasserfall und Text links, QSO-Assistent rechts über die volle Höhe (die Abstimm-Kachel ist ausgeblendet).
            // Der Rand zwischen Wasserfall und Text lässt sich ziehen (wie in CWKey); ohne gespeicherte Höhe passt sie
            // sich der Fensterhöhe an, damit auf 720p-Bildschirmen mehrere Textzeilen sichtbar bleiben.
            double wh = _s.WaterHeight > 0 ? _s.WaterHeight : 300;
            var work = _work = new Grid { ColumnDefinitions = new ColumnDefinitions("*,8,272"), RowDefinitions = new RowDefinitions($"{wh.ToString(CultureInfo.InvariantCulture)},8,*") };
            work.RowDefinitions[0].MinHeight = 120;
            work.RowDefinitions[2].MinHeight = 110;
            Add(work, BuildMiddle(), 0);
            Add(work, BuildBottom(), 2);
            var split = new GridSplitter { ResizeDirection = GridResizeDirection.Rows, Background = Brushes.Transparent, MinHeight = 8, Cursor = new Cursor(StandardCursorType.SizeNorthSouth) };
            ToolTip.SetTip(split, "Ziehen: Wasserfall größer oder kleiner");
            split.DragCompleted += (_, _) => { _s.WaterHeight = Math.Round(work.RowDefinitions[0].ActualHeight); try { _s.Save(); } catch { } };
            Add(work, split, 1);
            var qso = BuildQso();
            Grid.SetRowSpan(qso, 3);
            Add(work, qso, 0, 2);
            if (_s.WaterHeight <= 0)
                work.SizeChanged += (_, e) =>
                {
                    if (_s.WaterHeight > 0) return;
                    // Text bekommt mindestens gut die Hälfte: auf 720p etwa 190 px Wasserfall
                    double h = Math.Clamp(e.NewSize.Height * 0.48, 140, 300);
                    work.RowDefinitions[0].Height = new GridLength(Math.Round(h));
                };
            Add(root, work, 4);
            Add(root, new StackPanel { Children = { BuildCqBar(), BuildContestBar() } }, 6);
            Add(root, BuildMacros(), 7);
            Add(root, BuildInput(), 9);
            // ganz oben die Update-Leiste, über allem die Abdunkelung (MainWindow.View.cs)
            var top = BuildUpdateBar();
            DockPanel.SetDock(top, Dock.Top);
            return new Panel { Children = { new DockPanel { Children = { top, root } }, _dim } };
        }

        private static void Add(Grid g, Control c, int row, int col = 0) { Grid.SetRow(c, row); Grid.SetColumn(c, col); g.Children.Add(c); }

        private Control BuildHeader()
        {
            // Spalte 1: S-Meter (⚙ › Anzeige), ausgeblendet = wie bisher
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("336,Auto,8,212,8,372,8,134,8,*") };
            _headerGrid = g;
            g.SizeChanged += (_, _) => FitMeter();   // auch bei Vollbild und Windows-Skalierung zuverlässig

            // Frequenz (Mausrad: ±10 Hz, mit Umschalt ±100 Hz)
            var top = new DockPanel();
            DockPanel.SetDock(_markRf, Dock.Right);
            top.Children.Add(_markRf);
            top.Children.Add(_vfoLabel);
            var fp = new DockPanel();
            DockPanel.SetDock(top, Dock.Top);
            fp.Children.Add(top);
            fp.Children.Add(_freqHost);   // Funkgeräte-Display (ApplyLooks)
            var freqCard = Ui.Card(fp, new Thickness(9, 6));
            freqCard.PointerWheelChanged += (_, e) =>
            {
                if (e.Handled) return;   // Mausrad über einer Ziffer: das erledigt die Ziffer selbst
                double d = e.Delta.Y != 0 ? e.Delta.Y : e.Delta.X;
                if (d != 0) _freqBig.Nudge(d > 0 ? 1 : -1);
                e.Handled = true;
            };
            _freqCard = freqCard;
            Add(g, freqCard, 0, 0);
            Add(g, BuildMeterCard(), 0, 1);

            // Band, Lizenz
            var bandBtn = new Button
            {
                Content = _band, Height = 32, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = Ui.B(Ui.Panel), BorderBrush = Ui.B(Ui.Border2), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7),
            };
            var menu = new MenuFlyout();
            foreach (var (name, hz) in RttyQrg)
            {
                var mi = new MenuItem { Header = $"{name}  ·  {hz / 1000.0:0.000} kHz" };
                long f = hz;
                mi.Click += (_, _) => _ = _st.Rig.SetFreqAsync(f);
                menu.Items.Add(mi);
            }
            bandBtn.Flyout = menu;
            ToolTip.SetTip(bandBtn, "Band wählen (RTTY-Frequenzen nach IARU Region 1)");
            var barGrid = new Grid { Height = 13 };
            barGrid.Children.Add(new Border { Child = _bandBar, VerticalAlignment = VerticalAlignment.Center });
            barGrid.Children.Add(_rttySeg);   // RTTY-Bereich des Bandes (IARU Region 1) als farbiger Abschnitt
            barGrid.Children.Add(_bandPos);
            _licBox.Child = _lic;
            var licRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _licBox, _licW } };
            var bandStack = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto,*,Auto") };
            Add(bandStack, bandBtn, 0); Add(bandStack, barGrid, 2); Add(bandStack, _rttyZone, 3); Add(bandStack, licRow, 5);
            ToolTip.SetTip(_rttyZone, "RTTY-Bereich nach IARU-Region-1-Bandplan, geprüft wird das Mark-Signal (Anzeige − Mark-Ton in DATA-LSB). Contests nutzen oft mehr Platz.");
            Add(g, Ui.Card(bandStack, new Thickness(14, 10)), 0, 3);

            // MODE BAUD SHIFT / S/N AFC LINK
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), RowDefinitions = new RowDefinitions("*,*") };
            string[] keys = { "MODE", "BAUD", "SHIFT", "S/N", "AFC", "LINK" };
            for (int i = 0; i < keys.Length; i++)
            {
                var v = Ui.MonoText("—", 19, true);
                var u = new TextBlock { FontFamily = Ui.Mono, FontSize = 11, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(3, 0, 0, 3) };
                _info[keys[i]] = v; _infoUnit[keys[i]] = u;
                var cell = new StackPanel { Spacing = 3, Children = { Ui.Label(keys[i]), new StackPanel { Orientation = Orientation.Horizontal, Children = { v, u } } } };
                var b = new Border
                {
                    Padding = new Thickness(13, 8), Child = cell, BorderBrush = Ui.B(Ui.Border),
                    BorderThickness = new Thickness(0, 0, i % 3 < 2 ? 1 : 0, i < 3 ? 1 : 0),
                };
                Grid.SetColumn(b, i % 3); Grid.SetRow(b, i / 3);
                grid.Children.Add(b);
            }
            Add(g, new Border { Background = Ui.B(Ui.Panel), BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Child = grid, ClipToBounds = true }, 0, 5);

            // Uhr
            var clock = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
            Add(clock, Ui.Label("UTC"), 0);
            _utc.VerticalAlignment = VerticalAlignment.Center;
            Add(clock, _utc, 1); Add(clock, _local, 2);
            Add(g, Ui.Card(clock, new Thickness(14, 11)), 0, 7);

            // Name und Knöpfe
            var brand = new Border
            {
                BorderBrush = Ui.B(Ui.AccentBorder), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(11, 5),
                Child = new TextBlock { Text = "RTTY · FT-991A Edition · DA6NEL", FontSize = 12, Foreground = Ui.B(Ui.Accent), TextTrimming = TextTrimming.CharacterEllipsis },
                HorizontalAlignment = HorizontalAlignment.Right,
                Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            };
            ToolTip.SetTip(brand, "Info: Version, Original (IonoTTY) und Lizenz");
            brand.PointerPressed += async (_, e) => { e.Handled = true; await new InfoWindow().ShowDialog(this); };
            _connect.Click += (_, _) => ToggleConnect();
            // Symboltasten mit LED wie oben rechts in CWKey 0.9.9: Logbuch (roter Punkt = Upload fehlgeschlagen) und Zahnrad
            _logDot = new Avalonia.Controls.Shapes.Ellipse { Width = 7, Height = 7, Fill = Ui.B(Ui.Bad), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -3, -5, 0), IsHitTestVisible = false, IsVisible = false };
            _bookBtn = Ui.IconBtn("notebook");
            _bookBtn.Content = new Grid { Children = { Ui.Icon("notebook", 14), _logDot } };
            _bookBtn.Click += (_, _) => OpenLogbook();
            var logBtn = _bookBtn;
            UpdateLogDot();
            var setBtn = Ui.IconBtn("settings");
            ToolTip.SetTip(setBtn, "Einstellungen");
            setBtn.Click += async (_, _) => await OpenSettings();
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right, Children = { _connect, logBtn, setBtn } };
            _onAir.Background = Ui.B(Ui.OnAir);
            _onAir.Child = new TextBlock { Text = "ON AIR", FontWeight = FontWeight.Bold, FontSize = 13, Foreground = Brushes.White };
            var right = _headRight = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto"), Margin = new Thickness(4, 0, 0, 0) };
            Add(right, brand, 0);
            Add(right, BuildWindowButtons(), 1);
            right.SizeChanged += (_, _) => UpdateFullButtons();
            _status.HorizontalAlignment = HorizontalAlignment.Right;
            Add(right, _status, 2);
            Add(right, btns, 3);
            Add(g, right, 0, 9);
            return g;
        }

        /// <summary>Übliche RTTY-Frequenzen (IARU Region 1).</summary>
        private static readonly (string, long)[] RttyQrg =
        {
            ("80 m", 3_590_000), ("40 m", 7_040_000), ("30 m", 10_142_000), ("20 m", 14_085_000), ("17 m", 18_100_000),
            ("15 m", 21_085_000), ("12 m", 24_920_000), ("10 m", 28_085_000), ("6 m", 50_300_000),
        };

        private Control BuildRigBar()
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center };
            p.Children.Add(_bAfc); p.Children.Add(_bRev); p.Children.Add(_bUos); p.Children.Add(_bKi);
            ToolTip.SetTip(_bAfc, "AFC: Decoder folgen der Station");
            ToolTip.SetTip(_bRev, "REV: Mark und Space vertauscht");
            ToolTip.SetTip(_bUos, "UOS: nach Leerzeichen zurück auf Buchstaben (Unshift on Space)");
            ToolTip.SetTip(_bKi, "KI-Decoder C (DeepRTTY) an/aus – nur 45,45 Bd / 170 Hz");
            _bAfc.Click += (_, _) => { _s.Afc = !_s.Afc; SaveAndApply(); };
            _bRev.Click += (_, _) => { _s.Reverse = !_s.Reverse; SaveAndApply(); };
            _bUos.Click += (_, _) => { _s.UnshiftOnSpace = !_s.UnshiftOnSpace; SaveAndApply(); };
            _bKi.Click += (_, _) => { _s.DeepDecoder = !_s.DeepDecoder; SaveAndApply(); };

            var r = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            _bFilter.Click += (_, _) =>
            {
                int cur = _st.Rig.FilterHz;
                int next = cur <= 0 || cur > 500 ? 300 : cur <= 300 ? 500 : 2400;
                _ = _st.Rig.SetFilterAsync(next);
            };
            ToolTip.SetTip(_bFilter, "Filterbreite: 300 → 500 → 2400 Hz");
            _bNb.Click += (_, _) => _ = _st.Rig.SetNoiseBlankerAsync(!_st.Rig.NoiseBlanker);
            _bDnr.Click += (_, _) => _ = _st.Rig.SetNoiseReductionAsync(!_st.Rig.NoiseReduction);
            _bNotch.Click += (_, _) => _ = _st.Rig.SetAutoNotchAsync(!_st.Rig.AutoNotch);
            ToolTip.SetTip(_bNotch, "Automatisches Notch (DNF) – kann bei RTTY Mark oder Space treffen");
            _bAtt.Click += (_, _) => _ = _st.Rig.SetAttenuatorAsync(!_st.Rig.Attenuator);
            _bAmp.Click += (_, _) => _ = _st.Rig.SetPreampAsync((_st.Rig.Preamp + 1) % 3);
            _bTune.Click += (_, _) => _ = _st.Rig.StartTuneAsync();
            _power.PropertyChanged += (_, e) =>
            {
                if (e.Property != Slider.ValueProperty) return;
                _powerText.Text = $"{(int)_power.Value} W";
            };
            _power.AddHandler(PointerReleasedEvent, (_, _) => SetPowerFromSlider(), Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, true);
            _power.KeyUp += (_, _) => SetPowerFromSlider();
            var lp = new TextBlock { Text = "Leistung", FontSize = 12, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
            foreach (var c in new Control[] { _meters, _bFilter, _bNb, _bDnr, _bNotch, _bAtt, _bAmp, lp, _power, _powerText, _bTune }) r.Children.Add(c);
            foreach (var b in new[] { _bFilter, _bNb, _bDnr, _bNotch, _bAtt, _bAmp, _bTune, _bAfc, _bRev, _bUos, _bKi }) b.FontSize = 13;
            _bTune.Foreground = Ui.B(Ui.AmberText);
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            Add(g, p, 0, 0); Add(g, r, 0, 1);
            return Ui.Card(g, new Thickness(10, 0));
        }

        private void SetPowerFromSlider()
        {
            _powerByUser = true;
            int w = (int)_power.Value;
            _s.TxPowerW = w;
            _ = _st.Rig.SetPowerAsync(w);
        }

        private Control BuildMiddle()
        {
            var g = new Grid();
            _water.MarkClicked += hz =>
            {
                _st.SetMark(hz, _s);
                _s.Save();
                ApplyToggles();
                _water.ClearColumns();
            };
            ToolTip.SetTip(_water, "Klick auf ein Signal rastet Mark (bernstein) und Space (cyan) ein · Mausrad zoomt · Ziehen verschiebt · Doppelklick zentriert");
            _water.Span = _s.WaterSpan;
            _water.SpanChanged += sp => _s.WaterSpan = Math.Round(sp);
            var w = _water;
            Add(g, Ui.Card(w, new Thickness(8)), 0, 0);

            // Abstimm-Kachel (Kreuz-Anzeige) auf Daniels Wunsch ausgeblendet; _tune wird weiter gefüttert, falls sie zurückkommt
            return g;
        }

        private bool _cmpRoom = true;
        // Platzbedarf der Decoder-Kachel: Kopf 42 + 2 Textzeilen + 3 Vergleichszeilen + Rufzeichen-Leiste
        private const double CmpNeed = 190, ChipsNeed = 140;
        private double _decH = 999;
        private Grid? _work;
        private Control? _cmpBox, _chipBox;
        private IBrush? _cmpFg;

        /// <summary>Vergleich und Rufzeichen-Leiste nach Platz ein-/ausblenden; der Knopf zeigt, wenn der Vergleich nur aus Platzmangel fehlt.</summary>
        private void UpdateCompareLook()
        {
            if (_cmpBox == null) return;
            _cmpBox.IsVisible = _compare.IsVisible && _cmpRoom;
            if (_chipBox != null) _chipBox.IsVisible = _decH >= ChipsNeed;
            Ui.Toggle(_bCompare, _compare.IsVisible);
            _cmpFg ??= _bCompare.Foreground;
            bool squeezed = _compare.IsVisible && !_cmpRoom;
            _bCompare.Content = squeezed ? "Vergleich ⇕" : "Vergleich";
            _bCompare.Foreground = squeezed ? Ui.B(Ui.Faint) : _cmpFg;
            ToolTip.SetTip(_bCompare, squeezed
                ? "Vergleich ausgeblendet: zu wenig Platz. Klick verkleinert den Wasserfall, oder die Trennlinie unter dem Wasserfall nach oben ziehen."
                : "Die drei Decoder einzeln; rot = von der Abstimmung überstimmt");
        }

        /// <summary>DX-Cluster (neu) verbinden oder trennen, wie in CWKey.</summary>
        // ✕ im Rufzeichenfeld (wie CWKey 0.9.8): leert Rufzeichen und QSO-Assistent
        private Border? _callClear;
        private static readonly IBrush ClearBg = new SolidColorBrush(Color.FromRgb(0x30, 0x36, 0x3D));
        private static readonly IBrush ClearHot = new SolidColorBrush(Color.FromRgb(0xDA, 0x36, 0x33));

        private Control BuildCallClear()
        {
            var x = new TextBlock { Text = "✕", FontSize = 10, Foreground = Ui.B(Ui.Text), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _callClear = new Border
            {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = ClearBg, Child = x,
                Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, Cursor = new Cursor(StandardCursorType.Hand),
                IsVisible = false,
            };
            ToolTip.SetTip(_callClear, "Rufzeichen und QSO-Assistent leeren");
            _callClear.PointerEntered += (_, _) => { _callClear.Background = ClearHot; x.Foreground = Brushes.White; };
            _callClear.PointerExited += (_, _) => { _callClear.Background = ClearBg; x.Foreground = Ui.B(Ui.Text); };
            _callClear.PointerPressed += (_, e) =>
            {
                e.Handled = true;
                ClearQsoFields();
                _callClear.IsVisible = false; _callClear.Background = ClearBg; x.Foreground = Ui.B(Ui.Text);
                _call.Focus();
            };
            return _callClear;
        }

        private void StartCluster()
        {
            _cluster?.Dispose();
            _cluster = null;
            Ui.Toggle(_bCluster, _s.ClusterOn);
            if (!_s.ClusterOn || string.IsNullOrWhiteSpace(_s.ClusterHost) || string.IsNullOrWhiteSpace(_s.MyCall)) { _water.Spots = new(); return; }
            var known = Rtty.Spots.ClusterPreset.Find(_s.ClusterHost, _s.ClusterPort);
            if (known == Rtty.Spots.ClusterPreset.Log4Om && !_s.ClusterLocalChecked) CheckLocalCluster();
            _cluster = new Rtty.Spots.ClusterClient(_s.ClusterHost.Trim(), _s.ClusterPort, _s.MyCall, known?.Command ?? "");
            _cluster.SpotReceived += sp => _awardSpots.Add(sp, "Cluster");
            _cluster.Start();
        }

        /// <summary>
        /// Einmal nach dem Update von 1.2.0: Steht noch die alte Vorgabe (Log4OM auf diesem PC) und antwortet dort nichts,
        /// auf den öffentlichen Cluster umstellen. Wer Log4OM später wieder auswählt, behält es.
        /// </summary>
        private async void CheckLocalCluster()
        {
            var old = Rtty.Spots.ClusterPreset.Log4Om; var pub = Rtty.Spots.ClusterPreset.Default;
            bool up = await Rtty.Spots.ClusterPreset.AnswersAsync(old.Host, old.Port);
            if (_s.ClusterLocalChecked || Rtty.Spots.ClusterPreset.Find(_s.ClusterHost, _s.ClusterPort) != old) return;
            _s.ClusterLocalChecked = true;
            if (!up) { _s.ClusterHost = pub.Host; _s.ClusterPort = pub.Port; }
            try { _s.Save(); } catch { }
            if (up) return;
            _text.AddInfo($"· DX-Cluster: Log4OM antwortet auf diesem PC nicht, umgestellt auf {pub.Title}, {pub.Host}:{pub.Port}. Ändern: ⚙ › Logbuch");
            StartCluster();
        }

        /// <summary>Spots im sichtbaren Bereich in Tonfrequenzen umrechnen (DATA-LSB: Ton = Anzeige − HF).</summary>
        private void UpdateSpots()
        {
            long dial = _st.Rig.FreqA;
            if (_cluster == null) { _water.SpotInfo = ""; if (_water.Spots.Count > 0) _water.Spots = new(); return; }
            string st = _cluster.Status;
            bool up = st.StartsWith("verbunden", StringComparison.Ordinal);
            if (dial <= 0) { _water.SpotInfo = "◆ Cluster: " + (up ? "keine Frequenz vom Funkgerät" : st); if (_water.Spots.Count > 0) _water.Spots = new(); return; }
            bool lsb = _water.Lsb;
            long lo = lsb ? dial - 3300 : dial + 100, hi = lsb ? dial - 100 : dial + 3300;
            _water.Spots = _cluster.Spots(lo, hi).Select(sp => ((double)(lsb ? dial - sp.FrequencyHz : sp.FrequencyHz - dial), sp.Call)).ToList();
            if (!up) _water.SpotInfo = "◆ Cluster: " + (st.Length > 0 ? st : "startet …");
            else
            {
                var near = _cluster.Spots(dial - 100_000, dial + 100_000);
                var all = _cluster.Spots(0, long.MaxValue);
                string next = near.Count == 0 ? "" : " · nächster: " + string.Join(", ", near.OrderBy(sp => Math.Abs(sp.FrequencyHz - dial)).Take(2)
                    .Select(sp => sp.Call + " " + (sp.FrequencyHz / 1000.0).ToString("0.0", Lang.De)));
                _water.SpotInfo = $"◆ Cluster verbunden · {_water.Spots.Count} im Bild · {near.Count} in ±100 kHz · {all.Count} gesamt{next}";
            }
            ToolTip.SetTip(_bCluster, "DX-Cluster an/aus: Spots hellblau ◆ im Wasserfall, Klick darauf stimmt ab. " + (st.Length > 0 ? st : "") + " · Adresse: ⚙ › Logbuch");
        }

        private Control BuildBottom()
        {
            var g = new Grid();
            var head = new DockPanel { Height = 42, Margin = new Thickness(16, 0, 8, 0) };
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            var clear = Ui.Btn("✕ Leeren");
            clear.Click += (_, _) => { _text.Clear(); _compare.Clear(); _st.Corrector.ClearSession(); UpdateCallChips(); };
            ToolTip.SetTip(clear, "Leert den Text, den Vergleich und die erkannten Rufzeichen");
            _bCompare.Click += (_, _) =>
            {
                // eingeschaltet, aber kein Platz: Wasserfall so weit verkleinern, dass der Vergleich passt
                if (_compare.IsVisible && !_cmpRoom && _work != null)
                {
                    double need = CmpNeed - _decH + 6;
                    double wh = Math.Max(_work.RowDefinitions[0].MinHeight, _work.RowDefinitions[0].ActualHeight - need);
                    _work.RowDefinitions[0].Height = new GridLength(Math.Round(wh));
                    _s.WaterHeight = Math.Round(wh); try { _s.Save(); } catch { }
                    return;
                }
                _compare.IsVisible = !_compare.IsVisible;
                UpdateCompareLook();
            };
            Ui.Toggle(_bCompare, true);
            _bRecord.Foreground = RecRed;
            _bRecord.Click += (_, _) => ToggleRecord();
            ToolTip.SetTip(_bRecord, "Empfang als WAV aufnehmen (für die Testbank und das Nachtraining)");
            _bCluster.Click += (_, _) => { _s.ClusterOn = !_s.ClusterOn; try { _s.Save(); } catch { } StartCluster(); };
            ToolTip.SetTip(_bCluster, "DX-Cluster an/aus: Spots hellblau ◆ im Wasserfall, Klick darauf stimmt ab. Adresse und Port: ⚙ › Logbuch");
            btns.Children.Add(_bCluster); btns.Children.Add(BuildDxButton()); btns.Children.Add(_bCompare); btns.Children.Add(_bRecord); btns.Children.Add(clear);
            DockPanel.SetDock(btns, Dock.Right);
            head.Children.Add(btns);
            head.Children.Add(new TextBlock { Text = "DEKODIERT · ABSTIMMUNG A/B/C", FontSize = 11, LetterSpacing = 0.6, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center });
            _text.CallClicked += SetCall;

            var cmpBox = new Border { BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(16, 6), Child = _compare };
            _cmpBox = cmpBox;
            var chips = new DockPanel { Margin = new Thickness(14, 6) };
            var cl = new TextBlock { Text = "Rufzeichen erkannt:", FontSize = 12, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            DockPanel.SetDock(cl, Dock.Left);
            chips.Children.Add(cl); chips.Children.Add(_calls);
            var chipBox = new Border { BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(0, 1, 0, 0), Child = chips, MinHeight = 42 };

            // Kopf, Text, Vergleich, Rufzeichen: der Text hat Vorrang. Ist die Kachel zu niedrig, tritt der Vergleich
            // zurück (statt sich über Text und Knöpfe zu legen); er kommt wieder, sobald Platz ist.
            var dec = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto"), ClipToBounds = true };
            dec.RowDefinitions[1].MinHeight = 44;
            Add(dec, head, 0);
            Add(dec, new Border { BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(0, 1, 0, 0), Child = _text }, 1);
            Add(dec, cmpBox, 2);
            Add(dec, chipBox, 3);
            _chipBox = chipBox;
            dec.SizeChanged += (_, e) => { _decH = e.NewSize.Height; _cmpRoom = _decH >= CmpNeed; UpdateCompareLook(); };
            UpdateCompareLook();
            Add(g, Ui.Card(dec, new Thickness(0)), 0, 0);
            return g;
        }

        private Control BuildQso()
        {
            // QSO-Assistent (kompakt: passt über die Makro-Leiste; im Contest Austausch statt Name/QTH)
            // wie CWKey: kleiner Link-Knopf in Bernstein
            var qrz = new Button { Content = "QRZ.com ↗", FontSize = 12, Padding = new Thickness(8, 2), MinHeight = 0, CornerRadius = new CornerRadius(5), Background = Brushes.Transparent, BorderBrush = Ui.B(Ui.Amber), BorderThickness = new Thickness(1), Foreground = Ui.B(Ui.AmberText), VerticalAlignment = VerticalAlignment.Center };
            qrz.Click += (_, _) => { var c = _call.Text?.Trim(); if (!string.IsNullOrEmpty(c)) OpenPath("https://www.qrz.com/db/" + Uri.EscapeDataString(c)); };
            var callRow = new DockPanel();
            DockPanel.SetDock(qrz, Dock.Right);
            BuildAssistParts();
            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { qrz, _entityBox } };
            DockPanel.SetDock(right, Dock.Right);
            callRow.Children.Clear();
            callRow.Children.Add(right); callRow.Children.Add(_qCall);
            _qCall.FontSize = 24;
            _qBadgeBox.Child = _qBadge;
            _qBadgeBox.HorizontalAlignment = HorizontalAlignment.Left;
            var fields = new Grid { ColumnDefinitions = new ColumnDefinitions("*,8,*"), RowDefinitions = new RowDefinitions("Auto,6,Auto") };
            Add(fields, Field("RST gesendet", _rstS), 0, 0); Add(fields, Field("RST erhalten", _rstR), 0, 2);
            _nameField = Field("Name", _name); _qthField = Field("QTH", _qth); _exchField = Field("Austausch erhalten", _exch);
            Add(fields, _nameField, 2, 0); Add(fields, _qthField, 2, 2);
            Grid.SetColumnSpan(_exchField, 3); Add(fields, _exchField, 2, 0);
            _exch.FontFamily = Ui.Mono;
            foreach (var b in new[] { _exch, _rstR, _name, _qth }) HookAutoFill(b);
            var qso = new StackPanel { Spacing = 7, Children = { _qTitle, callRow, _qBadgeBox, _badges, _details, fields, _qrzStatus, _recentLink } };
            var qCard = Ui.Card(new ScrollViewer { Content = qso, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto }, new Thickness(14, 10));
            ToolTip.SetTip(qCard, "Rufzeichen im Text anklicken übernimmt es. Strg + L loggt; im Contest F9 loggt, F10 verwirft.");
            UpdateAssistMode();
            return qCard;
        }

        private static StackPanel Field(string label, TextBox box)
        {
            box.Height = 30; box.MinHeight = 30; box.FontSize = 15; box.Padding = new Thickness(8, 3);
            return new StackPanel { Spacing = 3, Children = { Ui.Label(label), box } };
        }

        private Control BuildInput()
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,8,130,8,Auto,8,Auto") };
            _input.Height = 40; _call.Height = 40; _call.FontWeight = FontWeight.Bold;
            _input.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    string t = _input.Text ?? "";
                    _input.Text = "";
                    if (t.Length > 0) _ = _st.SendAsync(Expand(t) + " ");
                    e.Handled = true;
                }
            };
            _call.InnerRightContent = BuildCallClear();
            _call.TextChanged += (_, _) => { UpdateQso(); RefreshMacros(); if (_callClear != null) _callClear.IsVisible = !string.IsNullOrWhiteSpace(_call.Text); };
            _logBtn.Height = 40; _stopBtn.Height = 40;
            // Log QSO und Stop im Frontplatten-Stil wie CWKey 0.9.9: grüne bzw. rote Schrift, getönter Rand, LED, Tastenkürzel als Schild
            Ui.Style(_logBtn, Ui.ButtonStyle.Log); Ui.Style(_stopBtn, Ui.ButtonStyle.Stop);
            _logBtn.Content = Ui.KeyLabel("LOG QSO", "Strg L", Ui.LogText); _stopBtn.Content = Ui.KeyLabel("STOP", "Esc", Ui.StopText);
            _logBtn.Padding = _stopBtn.Padding = new Thickness(12, 2);
            _logBtn.VerticalAlignment = _stopBtn.VerticalAlignment = VerticalAlignment.Stretch;
            _logBtn.Click += (_, _) => LogQso();
            _stopBtn.Click += (_, _) => { _cq.Stop(Rtty.Tx.CqRepeat.StopReason.User); _st.Abort(); };
            _input.TextChanged += (_, _) => { if (!string.IsNullOrEmpty(_input.Text)) _cq.Stop(Rtty.Tx.CqRepeat.StopReason.Typing); };
            Add(g, _input, 0, 0); Add(g, _call, 0, 2); Add(g, _logBtn, 0, 4); Add(g, _stopBtn, 0, 6);
            return g;
        }

        // ================================================================ Betrieb

        private int _tick;

        private void Tick()
        {
            _tick++;
            _st.Tick();
            CqTick();
            if (_tick % 10 == 0) UpdateSpots();
            if (_tick % 20 == 5) { AwardTick(); DxTick(); }
            if (_tick % 10 == 7) { RememberBounds(); CheckForUpdate(); }
            var es = _st.Status;
            _water.Now = es.Time;
            _water.Mark = _s.Mark; _water.Space = _s.Space; _water.Baud = _s.Baud;
            _water.BinHz = _st.Waterfall.BinHz;
            _water.DialHz = _st.Rig.FreqA; _water.Lsb = _st.Rig.ModeCode == '\0' || Rtty.Rig.YaesuCat.IsLowerSideband(_st.Rig.ModeCode);
            var cols = _st.Waterfall.Take();
            if (cols.Count > 0)
            {
                _water.AddColumns(cols);
                var last = cols[^1].db;
                // Abstimmkreuz: Pegel an Mark und Space über dem Rauschen
                double Lvl(double hz)
                {
                    int k = (int)Math.Round(hz / _st.Waterfall.BinHz);
                    double v = Math.Max(last[Math.Clamp(k, 0, last.Length - 1)], last[Math.Clamp(k + 1, 0, last.Length - 1)]);
                    var band = last.Skip((int)(300 / _st.Waterfall.BinHz)).Take((int)(2400 / _st.Waterfall.BinHz)).OrderBy(x => x).ToArray();
                    double floor = band.Length > 0 ? band[band.Length / 3] : v - 30;
                    return Math.Clamp((v - floor) / 30.0, 0, 1);
                }
                _tune.Push(Lvl(_s.Mark), Lvl(_s.Space));
            }
            _water.InvalidateVisual();

            _info["S/N"].Text = es.Acquired != 0 ? $"{es.SnrDb:0}" : "—"; _infoUnit["S/N"].Text = "dB";
            _info["AFC"].Text = _s.Afc && es.Acquired != 0 ? $"{es.CentreHz:+0;-0;0}" : "—"; _infoUnit["AFC"].Text = "Hz";
            bool tuned = es.Acquired != 0 && es.SqOpen != 0;
            _tuneState.Text = !tuned ? "Kein Signal" : Math.Abs(es.CentreHz) < 8 ? "Abgestimmt" : es.CentreHz > 0 ? "Zu tief" : "Zu hoch";
            _tuneState.Foreground = Ui.B(tuned && Math.Abs(es.CentreHz) < 8 ? Ui.Ok : Ui.Dim);
            _tuneHz.Text = es.Acquired != 0 ? $"{es.CentreHz:+0;-0;0} Hz" : "";
            if (_tick % 5 == 0)
            {
                var now = DateTime.UtcNow;
                _utc.Text = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                _local.Text = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture) + (_s.MyLocator.Length > 0 ? " · " + _s.MyLocator.ToUpperInvariant() : "");
                string deep = es.DeepState switch { 1 => $"C {es.DeepLag:0.0} s", 2 => "C nur 45,45/170", 3 => "C fehlt", _ => "C aus" };
                _status.Text = $"{_st.Rig.Status} · {deep}" + (_st.AudioError.Length > 0 ? " · " + _st.AudioError : "");
            }
            if (_st.Transmitting) UpdateMeters();
            UpdateSMeter();
            if (_tick % 2 == 0) ShowLcd();
        }

        private void UpdateRig()
        {
            var r = _st.Rig;
            long hz = r.FreqA;
            ShowLcd();
            // DATA-LSB: die HF des Mark-Tons liegt um den Mark-Ton unter der Anzeige
            _markRf.Text = hz > 0 ? $"Mark {(hz - (long)_s.Mark).ToString("N0", Rtty.Lang.De)} Hz" : "";
            var band = BandPlan.Find(hz);
            _band.Text = band?.Name ?? "—";
            UpdateRttyZone(band, hz);
            if (band != null && _bandBar.Bounds.Width > 0)
                _bandPos.Margin = new Thickness(BandPlan.Position(band, hz) * _bandBar.Bounds.Width, 0, 0, 0);
            var lc = License.Check(_s.LicenseClass, hz);
            if (lc.Unset) { _lic.Text = "KLASSE ?"; _licBox.Background = Ui.B(Ui.ButtonBg); _lic.Foreground = Ui.B(Ui.Dim); _licW.Text = "⚙ › Station"; }
            else if (lc.Allowed) { _lic.Text = "KLASSE " + lc.ClassName; _licBox.Background = Ui.B(Ui.OkFill); _lic.Foreground = Ui.B(Ui.Ok); _licW.Text = $"max. {lc.MaxW} W PEP"; }
            else { _lic.Text = "KLASSE " + lc.ClassName; _licBox.Background = Ui.B(Ui.BadFill); _lic.Foreground = Ui.B(Ui.Bad); _licW.Text = hz > 0 ? "hier nicht erlaubt" : "keine Frequenz"; }
            _info["MODE"].Text = r.ModeCode == '8' ? "RTTY" : r.ModeName;
            _infoUnit["MODE"].Text = r.ModeCode == '8' ? "DATA-L" : "";
            _info["MODE"].Foreground = Ui.B(r.ModeCode == '8' || r.ModeCode == '\0' ? Ui.Text : Ui.Call);
            _info["LINK"].Text = r.LinkName;
            _info["LINK"].Foreground = Ui.B(r.Ready ? Ui.Ok : Ui.Bad);
            _connect.Content = r.Connected ? "Trennen" : "Verbinden";
            Ui.Toggle(_bNb, r.NoiseBlanker); Ui.Toggle(_bDnr, r.NoiseReduction); Ui.Toggle(_bNotch, r.AutoNotch); Ui.Toggle(_bAtt, r.Attenuator);
            _bAmp.Content = r.Preamp switch { 1 => "AMP1", 2 => "AMP2", _ => "IPO" };
            Ui.Toggle(_bAmp, r.Preamp > 0);
            // wie CWKey: „FILTER 500 ⌄“, Wert in Bernstein, LED immer an (Filter wirkt immer)
            _bFilter.Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6,
                Children =
                {
                    new TextBlock { Text = "FILTER", VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = r.FilterHz > 0 ? r.FilterHz.ToString(CultureInfo.InvariantCulture) : "—", Foreground = Ui.B(Ui.AmberText), VerticalAlignment = VerticalAlignment.Center },
                },
            };
            Ui.Toggle(_bFilter, r.FilterHz > 0);
            Ui.Toggle(_bTune, r.Tuning);
            int max = r.MaxPowerW;
            if (!lc.Unset && lc.Allowed) max = Math.Min(max, lc.MaxW);
            _power.Maximum = Math.Max(5, max);
            if (r.PowerW > 0 && !_power.IsPointerOver && !_powerByUser) _power.Value = Math.Min(r.PowerW, _power.Maximum);
            _powerByUser = false;
            foreach (var c in new Control[] { _bFilter, _bNb, _bDnr, _bNotch, _bAtt, _bAmp, _power, _bTune }) c.IsEnabled = r is not AudioOnlyRig;
        }

        /// <summary>Bandplan: liegt das Mark-Signal im RTTY-Bereich? Text unter dem Balken, Abschnitt im Balken.</summary>
        private void UpdateRttyZone(Band? band, long dialHz)
        {
            long markRf = dialHz - (long)_s.Mark;   // DATA-LSB: Mark liegt um den Mark-Ton unter der Anzeige
            var r = band != null ? BandPlan.RttyRange(band) : null;
            if (band == null || dialHz <= 0) { _rttyZone.Text = dialHz > 0 ? "Außerhalb der Amateurfunkbänder" : ""; _rttyZone.Foreground = Ui.B(Ui.Dim); _rttySeg.IsVisible = false; return; }
            if (r is not { } seg) { _rttyZone.Text = $"Kein RTTY-Bereich auf {band.Name}"; _rttyZone.Foreground = Ui.B(Ui.Dim); _rttySeg.IsVisible = false; return; }
            string range = $"{BandPlan.Mhz(seg.Low)}–{BandPlan.Mhz(seg.High)}";
            bool inside = markRf >= seg.Low && markRf <= seg.High;
            _rttyZone.Text = inside ? $"Im RTTY-Bereich ({range})" : $"Außerhalb RTTY-Bereich ({range})";
            _rttyZone.Foreground = Ui.B(inside ? Ui.Ok : Ui.AmberText);
            double w = _bandBar.Bounds.Width;
            if (w > 0)
            {
                double a = BandPlan.Position(band, seg.Low) * w, b = BandPlan.Position(band, seg.High) * w;
                _rttySeg.Margin = new Thickness(a, 0, 0, 0);
                _rttySeg.Width = Math.Max(3, b - a);
                _rttySeg.Background = Ui.B(inside ? Ui.Ok : Ui.Amber);
                _rttySeg.IsVisible = true;
            }
        }

        private void UpdateMeters()
        {
            var r = _st.Rig;
            string s = "";
            if (!double.IsNaN(r.TxPowerW)) s += $"PO {r.TxPowerW:0} W  ";
            if (!double.IsNaN(r.TxSwr)) s += $"SWR {r.TxSwr:0.0}  ";
            if (!double.IsNaN(r.TxAlc)) s += $"ALC {r.TxAlc * 100:0} %  ";
            int left = _st.Pending;
            if (left > 0) s += $"noch {left * 7.5 / _s.Baud:0} s";
            _meters.Text = s;
            _meters.Foreground = Ui.B(!double.IsNaN(r.TxAlc) && r.TxAlc > 0.3 ? Ui.Bad : Ui.Dim);
            if (!double.IsNaN(r.TxAlc) && r.TxAlc > 0.3) ToolTip.SetTip(_meters, "ALC schlägt aus: Tonpegel senken (⚙ › Audio), sonst wird das Signal breit");
        }

        private void OnTx(bool on)
        {
            _onAir.IsVisible = on;
            _water.Transmitting = on;
            if (!on) { _meters.Text = ""; CqTxEnded(); }
            if (on) _text.BeginTx(); else _text.EndTx();
        }

        private void OnLog(string line)
        {
            Program.LogToFile(line);
            if (line.Contains("bereit") || line.Contains("keine Antwort") || line.Contains("Fehler") || line.Contains("Audio") || line.Contains("abgebrochen") || line.Contains("Lizenz"))
                _text.AddInfo("· " + line);
        }

        private void OnKey(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { _cq.Stop(Rtty.Tx.CqRepeat.StopReason.User); _st.Abort(); e.Handled = true; return; }
            if (e.Key == Key.F1 && e.KeyModifiers.HasFlag(KeyModifiers.Shift)) { ToggleCq(); e.Handled = true; return; }
            if (e.Key >= Key.F1 && e.Key <= Key.F8) { RunMacro(e.Key - Key.F1); e.Handled = true; return; }
            if (e.Key == Key.F9 && _s.ContestMode) { ContestLogNext(); e.Handled = true; return; }
            if (e.Key == Key.F11) { SetFullScreen(!_full); e.Handled = true; return; }
            if (e.Key == Key.F10 && _s.ContestMode) { ContestDiscard(); e.Handled = true; return; }
            if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.Key is Key.D1 or Key.D2 or Key.D3 or Key.NumPad1 or Key.NumPad2 or Key.NumPad3)
            {
                SetBank(e.Key is Key.D1 or Key.NumPad1 ? 0 : e.Key is Key.D2 or Key.NumPad2 ? 1 : 2);
                e.Handled = true; return;
            }
            if (e.Key == Key.L && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { LogQso(); e.Handled = true; }
        }

        private bool TxAllowed()
        {
            if (string.IsNullOrWhiteSpace(_s.MyCall))
            {
                _text.AddInfo("· Senden erst mit eigenem Rufzeichen: ⚙ › Station.");
                return false;
            }
            var lc = License.Check(_s.LicenseClass, _st.Rig.FreqA);
            if (!lc.Unset && !lc.Allowed && _st.Rig.FreqA > 0)
            {
                _text.AddInfo($"· Lizenzwächter: Klasse {lc.ClassName} darf auf {_st.Rig.FreqA / 1000.0:0.0} kHz nicht senden.");
                return false;
            }
            return true;
        }

        /// <summary>Makro-Platzhalter: {MYCALL} {MYNAME} {LOC} {CALL} {NAME} {QTH} {RST}.</summary>
        private string Expand(string t)
        {
            string call = (_call.Text ?? "").Trim().ToUpperInvariant();
            return t.Replace("{MYCALL}", _s.MyCall.ToUpperInvariant())
                .Replace("{MYNAME}", _s.MyName.ToUpperInvariant())
                .Replace("{LOC}", _s.MyLocator.ToUpperInvariant())
                .Replace("{CALL}", call)
                .Replace("{NAME}", (_name.Text ?? "").ToUpperInvariant())
                .Replace("{QTH}", (_qth.Text ?? "").ToUpperInvariant())
                .Replace("{RST}", _rstS.Text ?? "599")
                .Replace("{EXCH}", string.Join(' ', _s.ExchangeParts()))
                .Replace("{NR}", _s.ContestNr.ToString("D3", CultureInfo.InvariantCulture));
        }

        // ---- QSO-Assistent: Felder aus dem dekodierten Text übernehmen (wie CWKey), grün umrandet
        private readonly System.Text.StringBuilder _rxRecent = new();
        // automatisch eingetragene Werte; TextChanged kommt in Avalonia 11 verzögert, daher Vergleich mit dem Wert statt Merker
        private readonly Dictionary<TextBox, string> _autoFilled = new();

        private void AutoFill(string text)
        {
            if (_st.Transmitting) return;
            _rxRecent.Append(text);
            if (_rxRecent.Length > 240) _rxRecent.Remove(0, _rxRecent.Length - 240);
            if ((_call.Text ?? "").Trim().Length < 3) return;
            string recent = _rxRecent.ToString().Replace('\r', ' ').Replace('\n', ' ');
            if (_s.ContestMode)
            {
                var ex = QsoParse.Exchange(recent, _s.MyCall, _s.ContestRcvdFields);
                if (ex != null) Fill(_exch, ex);
            }
            else
            {
                var (rst, name, qth) = QsoParse.Ragchew(recent);
                if (rst != null) Fill(_rstR, rst);
                if (name != null) Fill(_name, name);
                if (qth != null) Fill(_qth, qth);
            }
        }

        /// <summary>Feld füllen, wenn es leer ist oder schon automatisch gefüllt war (von Hand Geschriebenes bleibt).</summary>
        private void Fill(TextBox box, string value)
        {
            string cur = (box.Text ?? "").Trim();
            bool mayChange = cur.Length == 0 || _autoFilled.ContainsKey(box) || (box == _rstR && cur == "599");
            if (!mayChange || (cur == value && _autoFilled.ContainsKey(box))) return;
            _autoFilled[box] = value;
            box.Text = value;
            box.BorderBrush = Ui.B(Ui.Ok);
            ToolTip.SetTip(box, "Grün umrandet: aus dem dekodierten Text übernommen");
        }

        private void HookAutoFill(TextBox box) => box.TextChanged += (_, _) =>
        {
            if (_autoFilled.TryGetValue(box, out var v) && (box.Text ?? "").Trim() == v) return;
            _autoFilled.Remove(box);
            box.BorderBrush = Ui.B(Ui.Border2);
        };

        private void ResetAutoFill()
        {
            _rxRecent.Clear();
            foreach (var b in _autoFilled.Keys) b.BorderBrush = Ui.B(Ui.Border2);
            _autoFilled.Clear();
        }

        private void SetCall(string call)
        {
            if (!string.Equals(call, (_call.Text ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) ResetAutoFill();
            _call.Text = call;
            _qsoStart = DateTime.UtcNow;
            UpdateQso();
        }

        private void UpdateQso()
        {
            string c = (_call.Text ?? "").Trim().ToUpperInvariant();
            _qCall.Text = c.Length > 0 ? c : "—";
            LookupStation(c.Length >= 3 ? c : "");
            if (c.Length < 3) { _qBadgeBox.IsVisible = false; return; }
            _qBadgeBox.IsVisible = true;
            bool worked = _logCalls.Contains(c);
            var ent = _st.Cty?.Lookup(c);
            if (_s.ContestMode)
            {
                EnsureContest();
                bool dupe = _contest!.IsDupe(c, _st.Rig.FreqA);
                _qBadge.Text = (dupe ? "DOPPELT auf diesem Band" : "Neu im Contest") + (ent != null ? " · " + ent.Name : "");
                _qBadgeBox.Background = Ui.B(dupe ? Ui.BadFill : Ui.OkFill);
                _qBadge.Foreground = Ui.B(dupe ? Ui.Bad : Ui.Ok);
                return;
            }
            // außerhalb des Contests zeigen die Schilder darunter (wie CWKey) „Neu auf …“ und „Erstes QSO“, das Land steht im QTH
            _qBadgeBox.IsVisible = false;
            _qBadge.Text = (worked ? "Schon im Log" : "Neu in RTTY") + (ent != null ? " · " + ent.Name : "");
            _qBadgeBox.Background = Ui.B(worked ? Ui.ButtonBg : Color.Parse("#3A2810"));
            _qBadge.Foreground = Ui.B(worked ? Ui.Text : Ui.Call);
        }

        private void UpdateCallChips()
        {
            var calls = _st.Corrector.SessionCalls.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).Where(c => c != _s.MyCall.ToUpperInvariant()).Take(6).ToList();
            if (calls.SequenceEqual(_calls.Children.OfType<Button>().Select(b => b.Content as string))) return;
            _calls.Children.Clear();
            foreach (var c in calls)
            {
                var b = new Button
                {
                    Content = c, Height = 24, MinHeight = 0, CornerRadius = new CornerRadius(12), Padding = new Thickness(11, 0), Margin = new Thickness(0, 0, 8, 0),
                    FontFamily = Ui.Mono, FontSize = 13, BorderThickness = new Thickness(1), VerticalContentAlignment = VerticalAlignment.Center,
                };
                // Rufzeichen-Schilder wie in CWKey: gewählt = Bernstein umrandet, sonst grau
                bool sel = c == (_call.Text ?? "").Trim().ToUpperInvariant();
                b.Background = Ui.B(sel ? Color.FromRgb(0x2A, 0x1C, 0x0C) : Ui.Btn2);
                b.BorderBrush = Ui.B(sel ? Ui.Amber : Ui.Border2);
                b.Foreground = Ui.B(sel ? Ui.AmberText : Ui.Text);
                b.Click += (_, _) => SetCall(c);
                _calls.Children.Add(b);
            }
        }

        private void LogQso()
        {
            string c = (_call.Text ?? "").Trim().ToUpperInvariant();
            if (c.Length < 3) return;
            if (_s.ContestMode) { LogContest(c); return; }
            var q = new Qso
            {
                Call = c, StartUtc = _qsoStart, EndUtc = DateTime.UtcNow, FrequencyHz = _st.Rig.FreqA, Mode = "RTTY",
                RstSent = _rstS.Text ?? "599", RstRcvd = _rstR.Text ?? "599", Name = _name.Text ?? "", Qth = _qth.Text ?? "", StationCall = _s.MyCall,
            };
            try
            {
                MainLog.Add(q);
                UpdateRecentLink(); _assistCall = "";
                _cq.Stop(Rtty.Tx.CqRepeat.StopReason.Logged);
                _st.Corrector.ClearSession(); UpdateCallChips();
                _ = UploadQsoAsync(q);
                _logbook?.Reload();
                _logCalls.Add(c);
                _st.Corrector.KnownCalls.Add(c);
                _text.AddInfo($"· geloggt: {c} {q.FrequencyHz / 1000.0:0.0} kHz RST {q.RstSent}/{q.RstRcvd} → {MainLog.FilePath}");
                _call.Text = ""; _name.Text = ""; _qth.Text = ""; _rstS.Text = "599"; _rstR.Text = "599";
                ResetAutoFill();
            }
            catch (Exception ex) { _text.AddInfo("· Logbuch: " + ex.Message); }
        }

        private void ToggleRecord()
        {
            bool on = _st.ToggleRecording(out string path);
            Ui.Toggle(_bRecord, on);
            _text.AddInfo(on ? $"· Aufnahme läuft: {path}" : $"· Aufnahme gespeichert: {path}");
        }

        private void ToggleConnect()
        {
            if (_st.Rig.Connected) { _linkOff = true; _st.Disconnect(); UpdateRig(); }
            else { _linkOff = false; _st.Start(_s); _st.Rig.StateChanged += () => Dispatcher.UIThread.Post(UpdateRig); }
        }

        private void ApplyToggles()
        {
            Ui.Toggle(_bAfc, _s.Afc); Ui.Toggle(_bRev, _s.Reverse); Ui.Toggle(_bUos, _s.UnshiftOnSpace); Ui.Toggle(_bKi, _s.DeepDecoder);
            _info["BAUD"].Text = _s.Baud.ToString("0.##", Rtty.Lang.De);
            _info["SHIFT"].Text = $"{_s.Shift:0}"; _infoUnit["SHIFT"].Text = "Hz";
        }

        private void SaveAndApply()
        {
            try { _s.Save(); } catch { }
            _st.ApplyRtty();
            ApplyToggles();
        }

        private async System.Threading.Tasks.Task OpenSettings(string? tab = null)
        {
            var w = DimFor(new SettingsWindow(_s.Clone(), tab));
            // ⚙ › Anzeige: Auswahl sofort im Hauptfenster zeigen, dafür dort nicht abdunkeln; Abbrechen stellt zurück
            w.DisplayPage += on => { _dimOff = on; UpdateDim(); };
            w.LookChanged += (f, m) => { _look = (f, m); ApplyLooks(); };
            var res = await w.ShowDialog<AppSettings?>(this);
            _dimOff = false; UpdateDim();
            bool previewed = _look != null;
            _look = null;
            if (res == null) { if (previewed) ApplyLooks(); return; }
            _s = res;
            _awardWin?.UseSettings(_s); _dxWin?.UseSettings(_s);
            MainLog.Custom = _s.LogFile;
            UpdateRecentLink(); _assistCall = ""; UpdateQso();
            StartCluster();
            try { _s.Save(); Program.LogToFile($"Einstellungen gespeichert: Frequenzanzeige {_s.FreqLook}, S-Meter {_s.MeterLook}"); }
            catch (Exception ex) { _text.AddInfo("· Einstellungen: " + ex.Message); Program.LogToFile("Einstellungen speichern: " + ex.Message); }
            RefreshMacros();
            ApplyLooks();
            ApplyToggles();
            _linkOff = false;
            _st.Start(_s);
            _st.Rig.StateChanged += () => Dispatcher.UIThread.Post(UpdateRig);
            UpdateRig();
        }

        private static void OpenPath(string p)
        {
            try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); } catch { }
        }
    }
}
