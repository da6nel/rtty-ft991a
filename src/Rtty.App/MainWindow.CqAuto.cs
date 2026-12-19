// RTTY · FT-991A Edition · DA6NEL — CQ-Automatik auf F1, wie in CWKey FT-991A Edition 0.9.9 (MainWindow.CqAuto.cs)
// SPDX-License-Identifier: GPL-3.0-or-later
//
// Die Logik steckt in Rtty.Tx.CqRepeat (ohne Oberfläche und Funkgerät, unverändert aus CWKey).
// Hier nur die Anbindung: ↻ im F1-Knopf, Umschalt + F1, grüne Leiste über den Makros, Balken der Hörpause im Knopf,
// und die Stellen, an denen die Automatik aufhört (Esc, Tippen, anderes Makro, Loggen, Abstimmen, Antwort).

using System;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Rtty.Tx;

namespace Rtty.App
{
    public sealed partial class MainWindow
    {
        private readonly CqRepeat _cq = new();
        private readonly StringBuilder _cqHeard = new();
        private int _cqMacro = -1;            // Index des wiederholten Makros (0, 8 oder 16)
        private long _cqFreq;                 // Frequenz beim Start: Abstimmen beendet die Automatik
        private bool _cqSending;
        private ToggleButton _cqToggle = null!;
        private Border _cqProgress = null!, _cqBar = null!;
        private Grid _cqTrack = null!;
        private TextBlock _cqTitle = null!, _cqText = null!, _cqHelp = null!;
        private Button _cqStop = null!;
        private Path _cqIcon = null!;
        private DateTime _cqBarUntil;

        private static readonly Color CqGreen = Color.FromRgb(0x3F, 0xB9, 0x50);
        private static readonly IBrush CqGreenBrush = new SolidColorBrush(CqGreen);
        private static readonly IBrush CqBg = new SolidColorBrush(Color.FromRgb(0x0F, 0x1F, 0x14));
        private static readonly IBrush CqLine = new SolidColorBrush(Color.FromRgb(0x23, 0x86, 0x36));
        private static readonly IBrush CqAmber = new SolidColorBrush(Color.FromRgb(0xD2, 0x99, 0x22));
        private static readonly IBrush CqAmberBg = new SolidColorBrush(Color.FromRgb(0x21, 0x1A, 0x0B));
        private static readonly IBrush CqAmberLine = new SolidColorBrush(Color.FromRgb(0x9E, 0x6A, 0x03));

        /// <summary>Pfeil im Kreis (↻) als Grafik, damit er in jeder Schrift gleich aussieht.</summary>
        private static Path LoopIcon(IBrush brush, double size = 13, double stroke = 2.2) => new()
        {
            Data = Geometry.Parse("M21,12 A9,9 0 1 1 18,5.3 M21,3 L21,9 L15,9"),
            Stroke = brush, StrokeThickness = stroke, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
            Width = size, Height = size, Stretch = Stretch.Uniform,
        };

        /// <summary>Höhe von ↻ und Stift: Großbuchstabenhöhe der Makro-Schrift (12 pt).</summary>
        private const double CqIconSize = 10;

        /// <summary>F1-Platz: rechts in der Taste ↻, unten der Balken der Hörpause.</summary>
        private void AddCqToSlot(Grid slot)
        {
            _cqToggle = new ToggleButton
            {
                Width = CqIconSize + 6, Height = CqIconSize + 6, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), CornerRadius = new CornerRadius(3),
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 11, 0),
                HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                Content = LoopIcon(Ui.B(Ui.Dim), CqIconSize, 1.3),
            };
            foreach (var k in new[] { "ToggleButtonBackgroundChecked", "ToggleButtonBackgroundCheckedPointerOver", "ToggleButtonBackgroundCheckedPressed", "ToggleButtonBackgroundPointerOver", "ToggleButtonBackgroundPressed" })
                _cqToggle.Resources[k] = Brushes.Transparent;
            foreach (var k in new[] { "ToggleButtonBorderBrushChecked", "ToggleButtonBorderBrushCheckedPointerOver", "ToggleButtonBorderBrushPointerOver" })
                _cqToggle.Resources[k] = Brushes.Transparent;
            ToolTip.SetTip(_cqToggle, "CQ-Automatik: wiederholt F1 mit Hörpause (Umschalt + F1). Esc stoppt");
            _cqToggle.Click += (_, _) => ToggleCq();
            _cqProgress = new Border { Height = 3, Width = 0, HorizontalAlignment = HorizontalAlignment.Left, Background = CqGreenBrush, CornerRadius = new CornerRadius(0, 0, 0, 3) };
            _cqTrack = new Grid { Height = 3, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12, 0, 12, 3), IsVisible = false, ClipToBounds = true };
            _cqTrack.Children.Add(_cqProgress);
            slot.Children.Add(_cqToggle);
            slot.Children.Add(_cqTrack);
            _cq.SendRequested += CqSend;
            _cq.Stopped += CqStopped;
            _cq.Changed += UpdateCqLook;
        }

        /// <summary>Grüne Leiste über den Makros: Zähler, Restzeit, Stopp.</summary>
        private Control BuildCqBar()
        {
            _cqTitle = new TextBlock { FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 0) };
            _cqText = new TextBlock { FontFamily = Ui.Mono, FontSize = 12, Foreground = Ui.B(Ui.Text), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            _cqHelp = new TextBlock { FontSize = 11, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            _cqStop = new Button { Content = "Stopp", FontSize = 12, FontWeight = FontWeight.SemiBold, Padding = new Thickness(10, 2), MinHeight = 0, Background = Ui.B(Ui.BadFill), Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
            _cqStop.Click += (_, _) => { if (_cq.Active) _cq.Stop(CqRepeat.StopReason.User); else HideCqBar(); };
            _cqIcon = LoopIcon(CqGreenBrush, 14);
            var dock = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(_cqIcon, Dock.Left); DockPanel.SetDock(_cqTitle, Dock.Left);
            DockPanel.SetDock(_cqStop, Dock.Right); DockPanel.SetDock(_cqHelp, Dock.Right);
            dock.Children.AddRange(new Control[] { _cqIcon, _cqTitle, _cqStop, _cqHelp, _cqText });
            _cqBar = new Border { Child = dock, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Padding = new Thickness(10, 4, 6, 4), Margin = new Thickness(0, 0, 0, 6), IsVisible = false };
            return _cqBar;
        }

        /// <summary>Darf F1 der aktuellen Ebene wiederholen? Ebene 1 und Contest immer, Ragchew nur mit Schalter.</summary>
        private bool CqAllowedHere => _s.MacroBank != 1 || _s.CqAllBanks;

        private void ToggleCq()
        {
            if (_cq.Active) { _cq.Stop(CqRepeat.StopReason.User); return; }
            StartCq();
        }

        private void StartCq()
        {
            int idx = Math.Clamp(_s.MacroBank, 0, Settings.AppSettings.BankCount - 1) * 8;
            if (!CqAllowedHere) { _text.AddInfo("· CQ-Automatik auf Ebene 2 ist aus (⚙ › Makros)"); UpdateCqLook(); return; }
            if (idx >= _s.Macros.Count || string.IsNullOrWhiteSpace(_s.Macros[idx].Text)) { UpdateCqLook(); return; }
            if (!_st.Rig.Ready) { _text.AddInfo("· CQ-Automatik: Funkgerät nicht verbunden"); UpdateCqLook(); return; }
            if (!TxAllowed()) { UpdateCqLook(); return; }
            _cqMacro = idx;
            _cqFreq = _st.Rig.FreqA;
            _cqHeard.Clear();
            _cq.Pause = TimeSpan.FromSeconds(Math.Clamp(_s.CqPauseS, 2, 60));
            _cq.MaxCalls = Math.Clamp(_s.CqMaxCalls, 1, 99);
            _cq.MaxTime = TimeSpan.FromMinutes(Math.Clamp(_s.CqMaxMin, 1, 60));
            _cq.StopOnAnswer = _s.CqStopOnAnswer;
            _cq.Start(DateTime.UtcNow);
        }

        /// <summary>Vom Baustein: jetzt den Ruf senden.</summary>
        private void CqSend()
        {
            if (!_st.Rig.Ready || _cqMacro < 0 || _cqMacro >= _s.Macros.Count) { _cq.Stop(CqRepeat.StopReason.TxFailed); return; }
            string t = Expand(_s.Macros[_cqMacro].Text);
            if (t.Trim().Length == 0 || !TxAllowed()) { _cq.Stop(CqRepeat.StopReason.TxFailed); return; }
            _cqSending = true;
            try { _ = _st.SendAsync(t); } finally { _cqSending = false; }
        }

        /// <summary>Ein anderes Makro: Automatik beenden (nicht beim eigenen Ruf).</summary>
        private void CqOtherSend(int macro)
        {
            if (_cq.Active && !_cqSending && macro != _cqMacro) _cq.Stop(CqRepeat.StopReason.OtherMacro);
        }

        /// <summary>Senden ist zu Ende (aus OnTx).</summary>
        private void CqTxEnded()
        {
            if (!_cq.Active) return;
            _cqHeard.Clear();
            _cq.TxFinished(DateTime.UtcNow);
        }

        /// <summary>Neuer dekodierter Text (aus Shown).</summary>
        private void CqHeardText(string text)
        {
            if (_cq.Current == CqRepeat.Phase.Waiting) _cqHeard.Append(text);
        }

        /// <summary>Erstes Rufzeichen im gehörten Text, das nicht (fast) das eigene ist.</summary>
        private string? CqAnswerCall(string text)
        {
            string my = _s.MyCall.ToUpperInvariant();
            foreach (var w in text.ToUpperInvariant().Split(new[] { ' ', '\r', '\n', ',', '.', '?', '=', '-', ':' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (w.Length < 3 || w is "CQ" or "DE" or "TEST" or "RTTY") continue;
                if (_st.Corrector.IsCall(w) && !Near(w, my)) return w;
            }
            return null;
        }

        /// <summary>Gleich oder höchstens ein Zeichen anders (verlesenes eigenes Rufzeichen, z. B. DA6NED).</summary>
        private static bool Near(string a, string b)
        {
            if (a == b) return true;
            if (a.Length != b.Length) return false;
            int d = 0;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i] && ++d > 1) return false;
            return true;
        }

        /// <summary>Etwa alle 100 ms: nächster Ruf, Antwort, Abstimmen, Anzeige.</summary>
        private void CqTick()
        {
            if (_cqBar == null) return;
            var now = DateTime.UtcNow;
            if (_cq.Active)
            {
                long f = _st.Rig.FreqA;
                if (_cqFreq > 0 && f > 0 && Math.Abs(f - _cqFreq) > 100) { _cq.Stop(CqRepeat.StopReason.Tuned); return; }
                if (_cq.Current == CqRepeat.Phase.Waiting && _cqHeard.Length > 0)
                {
                    _cq.Heard(_cqHeard.ToString(), now, CqAnswerCall);
                    if (!_cq.Active) return;
                }
                _cq.Tick(now);
                UpdateCqLook();
            }
            else if (_cqBar.IsVisible && now > _cqBarUntil) HideCqBar();
        }

        private void CqStopped(CqRepeat.StopReason r)
        {
            // laufenden Ruf nur bei Esc/Stopp oder Abstimmen abbrechen; bei anderem Makro oder Tippen geht das Neue hinaus
            bool cut = r is CqRepeat.StopReason.User or CqRepeat.StopReason.Tuned;
            if (cut && _st.Transmitting) _st.Abort();
            if (r == CqRepeat.StopReason.Answer)
            {
                SetCall(_cq.AnswerCall);
                ShowCqBar("CQ-Automatik beendet", $"nach dem {_cq.Calls}. Ruf: Antwort von {_cq.AnswerCall}", "Rufzeichen steht im Feld", amber: true, seconds: 20);
            }
            else
            {
                string why = r switch
                {
                    CqRepeat.StopReason.MaxCalls => $"{_cq.Calls} Rufe gesendet",
                    CqRepeat.StopReason.MaxTime => "Höchstdauer erreicht",
                    CqRepeat.StopReason.Typing => "Text getippt",
                    CqRepeat.StopReason.OtherMacro => "anderes Makro",
                    CqRepeat.StopReason.Logged => "QSO geloggt",
                    CqRepeat.StopReason.Tuned => "Frequenz verstellt",
                    CqRepeat.StopReason.BandChanged => "Band gewechselt",
                    CqRepeat.StopReason.Swr => "SWR",
                    CqRepeat.StopReason.TxFailed => "Senden nicht möglich",
                    _ => "gestoppt",
                };
                HideCqBar();
                _text.AddInfo("· CQ-Automatik beendet: " + why);
            }
            UpdateCqLook();
        }

        private void ShowCqBar(string title, string text, string help, bool amber, double seconds)
        {
            _cqTitle.Text = title;
            _cqTitle.Foreground = amber ? CqAmber : CqGreenBrush;
            _cqIcon.Stroke = amber ? CqAmber : CqGreenBrush;
            _cqText.Text = text;
            _cqHelp.Text = help;
            _cqBar.Background = amber ? CqAmberBg : CqBg;
            _cqBar.BorderBrush = amber ? CqAmberLine : CqLine;
            _cqStop.Content = amber ? "✕" : "Stopp";
            _cqStop.Background = amber ? Ui.B(Ui.ButtonBg) : Ui.B(Ui.BadFill);
            _cqBar.IsVisible = true;
            _cqBarUntil = seconds > 0 ? DateTime.UtcNow.AddSeconds(seconds) : DateTime.MaxValue;
        }

        private void HideCqBar() { if (_cqBar != null) _cqBar.IsVisible = false; }

        /// <summary>Knopf, Balken und Leiste dem Zustand anpassen.</summary>
        private void UpdateCqLook()
        {
            if (_cqToggle == null || _macroButtons.Count == 0) return;
            var now = DateTime.UtcNow;
            bool on = _cq.Active;
            _cqToggle.IsChecked = on;
            _cqToggle.IsVisible = CqAllowedHere;
            UpdatePenLook();
            _cqToggle.Content = LoopIcon(on ? CqGreenBrush : Ui.B(Ui.Dim), CqIconSize, 1.3);
            var f1 = _macroButtons[0];
            if (on) { f1.BorderBrush = CqGreenBrush; f1.BorderThickness = new Thickness(1.5); f1.Background = CqBg; }
            else { f1.ClearValue(Button.BorderBrushProperty); f1.ClearValue(Button.BorderThicknessProperty); f1.ClearValue(Button.BackgroundProperty); }
            Ui.SetLed(f1, on);
            _cqTrack.IsVisible = on && _cq.Current == CqRepeat.Phase.Waiting;
            if (_cqTrack.IsVisible) _cqProgress.Width = Math.Max(0, _cqTrack.Bounds.Width) * _cq.PauseProgress(now);
            if (!on) return;
            int left = _cq.CallsLeft;
            int min = (int)Math.Ceiling(_cq.TimeLeft(now).TotalMinutes);
            string rest = $"noch {left} Rufe / {min} min";
            string text = _cq.Current == CqRepeat.Phase.Waiting
                ? $"{_cq.Calls}. Ruf · nächster in {Math.Ceiling(_cq.PauseLeft(now).TotalSeconds):0} s · {rest}"
                : $"{_cq.Calls}. Ruf wird gesendet · {rest}";
            ShowCqBar("CQ-Automatik", text, "Esc, Tippen, anderes Makro oder Abstimmen stoppt", amber: false, seconds: 0);
        }
    }
}
