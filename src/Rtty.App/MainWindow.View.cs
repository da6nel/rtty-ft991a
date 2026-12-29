// RTTY · FT-991A Edition · DA6NEL — Fenster: Vollbild (F11), Größe und Platz merken, Abdunkeln hinter Einstellungen und Logbuch,
// Hinweis auf neue Versionen. Nach CWKey FT-991A Edition 0.9.12.
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Rtty.Update;

namespace Rtty.App
{
    public sealed partial class MainWindow
    {
        internal static Version AppVersion => typeof(MainWindow).Assembly.GetName().Version ?? new Version(0, 0, 0);
        /// <summary>Testversion? Der Bau auf GitHub hängt dann „-test“ an die Version (build.yml).</summary>
        internal static bool IsTest => (typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "").Contains("-test", StringComparison.Ordinal);

        // ================================================================ Vollbild
        // Titelzeile und Windows-Leiste verschwinden; Esc bleibt allein für den Sende-Stopp.

        private Button _fullBtn = null!, _minBtn = null!, _updateBtn = null!;
        private TextBlock _fullText = null!;
        private Grid _headRight = null!;
        private bool _full;
        private WindowState _beforeFull = WindowState.Normal;
        private (double w, double h, PixelPoint pos)? _normalBounds;

        /// <summary>Mittlere Zeile oben rechts: ON AIR, Update, Minimieren (nur im Vollbild), Vollbild.</summary>
        private Control BuildWindowButtons()
        {
            _fullText = new TextBlock { Text = "VOLLBILD BEENDEN", FontFamily = Ui.Mono, FontSize = 11, Foreground = Ui.B(Ui.AmberText), Margin = new Thickness(6, 0, 2, 0), VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
            _fullBtn = Ui.IconBtn("maximize");
            _fullBtn.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { Ui.Icon("maximize", 14), _fullText } };
            _fullBtn.Click += (_, _) => SetFullScreen(!_full);
            _minBtn = Ui.IconBtn("minus");
            ToolTip.SetTip(_minBtn, "Minimieren (das Programm läuft weiter)");
            _minBtn.Click += (_, _) => WindowState = WindowState.Minimized;
            _updateBtn = Ui.IconBtn("download");
            _updateBtn.IsVisible = false;
            Ui.SetLed(_updateBtn, true);
            _updateBtn.Click += (_, _) => ShowUpdateBar(true);
            PropertyChanged += (_, e) => { if (e.Property == WindowStateProperty) OnWindowState((WindowState)e.OldValue!, (WindowState)e.NewValue!); };
            _onAir.VerticalAlignment = VerticalAlignment.Center;
            UpdateFullButtons();
            return new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Children = { _onAir, _updateBtn, _minBtn, _fullBtn },
            };
        }

        private void SetFullScreen(bool on)
        {
            if (on == _full) return;
            if (on)
            {
                RememberBounds();
                _beforeFull = WindowState == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;
                _full = true;
                WindowState = WindowState.FullScreen;
            }
            else
            {
                _full = false;
                WindowState = _beforeFull;
            }
            UpdateFullButtons();
        }

        private void OnWindowState(WindowState old, WindowState now)
        {
            if (!_full || now is WindowState.FullScreen or WindowState.Minimized) return;
            // Aus der Windows-Leiste zurückgeholt: wieder Vollbild. Avalonia meldet „normal“ aber auch kurz während des
            // Minimierens. Würde dann auf Vollbild geschaltet, zeichnet das Fenster nach dem Zurückholen nichts mehr neu;
            // deshalb erst nachsehen, ob es wirklich wieder offen ist.
            if (old == WindowState.Minimized) { Dispatcher.UIThread.Post(() => { if (_full && WindowState != WindowState.Minimized) WindowState = WindowState.FullScreen; }); return; }
            // Windows hat das Vollbild selbst beendet (z. B. Win + Pfeil)
            _full = false;
            UpdateFullButtons();
        }

        private void UpdateFullButtons()
        {
            Ui.SetLed(_fullBtn, _full);
            // „Vollbild beenden“ nur, wenn oben rechts Platz ist, sonst bleibt es beim Symbol
            _fullText.IsVisible = _full && _headRight != null && _headRight.Bounds.Width >= 330;
            _minBtn.IsVisible = _full;
            ToolTip.SetTip(_fullBtn, _full ? "Vollbild beenden (F11)" : "Vollbild (F11)");
        }

        // ================================================================ Größe und Platz merken

        /// <summary>Größe und Platz des normalen Fensters festhalten (nicht maximiert, nicht Vollbild).</summary>
        private void RememberBounds()
        {
            if (WindowState == WindowState.Normal && !_full && IsVisible && Width > 0 && Height > 0) _normalBounds = (Width, Height, Position);
        }

        /// <summary>Beim Start: Fenster wie zuletzt, aber nur, wenn es auf einem angeschlossenen Bildschirm liegt.</summary>
        private void RestoreBounds()
        {
            _beforeFull = _s.WinMax ? WindowState.Maximized : WindowState.Normal;
            if (_s.WinW <= 0 || _s.WinH <= 0) return;
            try
            {
                var pos = new PixelPoint(_s.WinX, _s.WinY);
                var sc = Screens.All.FirstOrDefault(x => TitleOnScreen(pos, _s.WinW, x.WorkingArea, x.Scaling));
                if (sc == null) return;   // Bildschirm fehlt: Vorgabe von Windows
                Width = Math.Clamp(_s.WinW, MinWidth, Math.Max(MinWidth, sc.WorkingArea.Width / sc.Scaling));
                Height = Math.Clamp(_s.WinH, MinHeight, Math.Max(MinHeight, sc.WorkingArea.Height / sc.Scaling));
                WindowStartupLocation = WindowStartupLocation.Manual;
                Position = pos;
                _normalBounds = (Width, Height, pos);
            }
            catch (Exception ex) { Program.LogToFile("Fensterplatz: " + ex.Message); }
        }

        /// <summary>Ist die Titelzeile gut greifbar (oben im Bild, mindestens 120 Pixel breit)?</summary>
        internal static bool TitleOnScreen(PixelPoint pos, double width, PixelRect area, double scale)
        {
            int left = Math.Max(pos.X, area.X), right = Math.Min(pos.X + (int)(width * scale), area.Right);
            return right - left >= 120 && pos.Y >= area.Y - 10 && pos.Y <= area.Bottom - 60;
        }

        /// <summary>Nach dem Öffnen: maximiert oder Vollbild wie beim letzten Mal, auf dem Bildschirm, auf dem das Fenster steht.</summary>
        private void RestoreState()
        {
            if (_s.WinMax) WindowState = WindowState.Maximized;
            if (_s.FullScreen) Dispatcher.UIThread.Post(() => { SetFullScreen(true); if (_s.WinMax) _beforeFull = WindowState.Maximized; }, DispatcherPriority.Background);
        }

        /// <summary>Beim Schließen in die Einstellungen übernehmen.</summary>
        private void StoreBounds()
        {
            RememberBounds();
            if (_normalBounds is { } b) { _s.WinW = Math.Round(b.w); _s.WinH = Math.Round(b.h); _s.WinX = b.pos.X; _s.WinY = b.pos.Y; }
            _s.FullScreen = _full;
            var st = _full ? _beforeFull : WindowState;
            if (st != WindowState.Minimized) _s.WinMax = st == WindowState.Maximized;
        }

        // ================================================================ Abdunkeln

        private static readonly IBrush DimDark = new SolidColorBrush(Color.FromArgb(0xA6, 0, 0, 0));
        /// <summary>Liegt über dem ganzen Fenster, lässt aber Klicks durch: STOP und Makros bleiben erreichbar.</summary>
        private readonly Border _dim = new() { Background = DimDark, IsVisible = false, IsHitTestVisible = false };
        private readonly HashSet<Window> _dimWindows = new();
        private bool _dimOff;

        /// <summary>Hauptfenster abdunkeln, solange <paramref name="w"/> offen ist; Esc stoppt das Senden auch von dort aus.</summary>
        private T DimFor<T>(T w) where T : Window
        {
            w.AddHandler(KeyDownEvent, (_, e) =>
            {
                if (e.Key != Key.Escape || !(_cq.Active || _st.Transmitting)) return;
                _cq.Stop(Rtty.Tx.CqRepeat.StopReason.User); _st.Abort(); e.Handled = true;
            }, RoutingStrategies.Tunnel);
            _dimWindows.Add(w); UpdateDim();
            w.Closed += (_, _) => { _dimWindows.Remove(w); UpdateDim(); };
            return w;
        }

        private void UpdateDim() => _dim.IsVisible = _dimWindows.Count > 0 && !_dimOff;

        // ================================================================ Update

        private Border _updateBar = null!;
        private TextBlock _updateText = null!, _updateHint = null!;
        private UpdateInfo? _updateInfo;
        private DateTime _updateNext = DateTime.UtcNow.AddSeconds(5);

        /// <summary>Kurz nach dem Start und dann alle 12 Stunden; ohne Internet passiert nichts.</summary>
        private async void CheckForUpdate()
        {
            if (DateTime.UtcNow < _updateNext) return;
            _updateNext = DateTime.UtcNow.AddHours(12);
            try
            {
                var u = await UpdateCheck.CheckAsync(AppVersion, IsTest);
                if (u == null || _updateInfo?.Tag == u.Tag) return;   // je Version nur einmal melden
                _updateInfo = u;
                Program.LogToFile($"Neue Version: {u.Tag} → {u.DownloadUrl}");
                ShowUpdateBar(true);
            }
            catch (Exception ex) { Program.LogToFile("Update-Prüfung: " + ex.Message); }
        }

        /// <summary>Leiste ganz oben: neue Version, Herunterladen, Neuerungen, Später.</summary>
        private Control BuildUpdateBar()
        {
            var name = new Border
            {
                Child = new TextBlock { Text = "UPDATE", FontSize = 11, FontFamily = Ui.Mono, LetterSpacing = 1, Foreground = Brushes.White, FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center },
                Background = Ui.B(Ui.Log), CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 2), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0),
            };
            _updateText = new TextBlock { FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Ui.B(Ui.Ok), VerticalAlignment = VerticalAlignment.Center };
            _updateHint = new TextBlock { FontSize = 12, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            var get = new Button { Content = "Herunterladen", Padding = new Thickness(14, 5), FontSize = 12, FontWeight = FontWeight.SemiBold, Background = Ui.B(Ui.Log), Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
            get.Click += (_, _) =>
            {
                if (_updateInfo is not { } u) return;
                OpenPath(u.DownloadUrl);
                _updateHint.Text = u.FileName.Length > 0 ? "Der Download startet im Browser. Danach das Programm schließen und die Datei öffnen" : "Die Download-Seite öffnet sich im Browser";
            };
            var news = Ui.Btn("Was ist neu? ›");
            news.Click += (_, _) => { if (_updateInfo is { } u) OpenPath(u.PageUrl); };
            var later = new Button { Content = "✕", Padding = new Thickness(8, 4), FontSize = 11, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center };
            ToolTip.SetTip(later, "Später: oben rechts bleibt ein leuchtender Knopf");
            later.Click += (_, _) => ShowUpdateBar(false);
            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { get, news, later } };
            var dock = new DockPanel();
            DockPanel.SetDock(name, Dock.Left); DockPanel.SetDock(right, Dock.Right); DockPanel.SetDock(_updateText, Dock.Left);
            dock.Children.Add(name); dock.Children.Add(right); dock.Children.Add(_updateText); dock.Children.Add(_updateHint);
            return _updateBar = new Border
            {
                Child = dock, Margin = new Thickness(8, 8, 8, 0), Padding = new Thickness(6, 4), CornerRadius = new CornerRadius(7),
                Background = Ui.B(Ui.Panel), BorderBrush = Ui.B(Ui.Ok), BorderThickness = new Thickness(1), IsVisible = false,
            };
        }

        private void ShowUpdateBar(bool open)
        {
            if (_updateInfo is not { } u) return;
            _updateText.Text = $"Version {u.Version.ToString(3)} ist da";
            _updateHint.Text = $"Du hast {AppVersion.ToString(3)}{(IsTest ? " (Testversion)" : "")}. Einstellungen und Logbuch bleiben erhalten";
            ToolTip.SetTip(_updateBtn, _updateText.Text);
            _updateBar.IsVisible = open;
            _updateBtn.IsVisible = !open;
        }
    }
}
