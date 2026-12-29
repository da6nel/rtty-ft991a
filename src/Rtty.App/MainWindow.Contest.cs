// RTTY · FT-991A Edition · DA6NEL — Makro-Ebenen 1 · 2 · 3, Contest-Leiste, Contest-Log mit laufender Nummer
// Aufbau und Gestaltung aus CWKey FT-991A Edition 0.9.9 (MainWindow.Contest.cs) übernommen, für RTTY angepasst
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Rtty.Logging;
using Rtty.Settings;

namespace Rtty.App
{
    public sealed partial class MainWindow
    {
        private readonly TextBox _exch = Ui.Input("", "z. B. 042 oder 5 NY");
        private StackPanel _nameField = null!, _qthField = null!, _exchField = null!;
        private readonly Button[] _bankButtons = new Button[AppSettings.BankCount];
        private readonly List<Button> _macroButtons = new();
        private Border _contestBar = null!;
        private TextBlock _cTitle = null!, _cExch = null!, _cCount = null!;
        private NumericUpDown _cNr = null!;
        private StackPanel _contestKeys = null!;
        private ContestLog? _contest;
        private bool _cNrUpdating;

        private static Color BankColor(int bank) => bank switch
        {
            1 => Color.FromRgb(0x3F, 0xB9, 0x50),
            2 => Color.FromRgb(0xA3, 0x71, 0xF7),
            _ => Color.FromRgb(0xFF, 0xB0, 0x42),
        };

        private static string BankName(int bank) => bank switch
        {
            1 => "Ebene 2 · Ragchew",
            2 => "Ebene 3 · Contest",
            _ => "Ebene 1 · Standard",
        };

        // ================================================================ Makro-Leiste

        private Control BuildMacros()
        {
            // drei kleine Ziffern übereinander links neben F1: Makro-Ebene (auch Strg + 1/2/3)
            var sel = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) };
            for (int i = 0; i < AppSettings.BankCount; i++)
            {
                int bank = i;
                var b = new Button
                {
                    Content = (i + 1).ToString(CultureInfo.InvariantCulture), FontSize = 9, FontWeight = FontWeight.SemiBold, Width = 20, Height = 13, MinHeight = 0, MinWidth = 0,
                    Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                    CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1),
                };
                b.Click += (_, _) => SetBank(bank);
                ToolTip.SetTip(b, BankName(bank) + $" · Strg + {i + 1}");
                _bankButtons[i] = b;
                sel.Children.Add(b);
            }
            // Makrotasten im Frontplatten-Stil (wie 0.9.9): erhaben, LED-Strich oben, F-Kürzel in der Farbe der Ebene
            var keys = new UniformGrid { Columns = 8, Rows = 1, Margin = new Thickness(-4, 0) };
            for (int i = 0; i < 8; i++)
            {
                int idx = i;
                var b = new Button
                {
                    Padding = new Thickness(12, 9, 12, 5), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                    Margin = new Thickness(4, 0), HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Center,
                    CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Classes = { "led" },
                };
                b.Click += (_, _) => RunMacro(idx);
                _macroButtons.Add(b);
                keys.Children.Add(BuildMacroSlot(idx, b));
            }
            // F9 / F10 nur in Ebene 3 (Contest)
            // F9 / F10 im selben Frontplatten-Stil wie die Makrotasten; nur das F-Kürzel trägt die Funktionsfarbe
            Button Key(string key, string text, Color accent)
            {
                var k = new Border
                {
                    Child = new TextBlock { Text = key, FontFamily = Ui.Mono, FontSize = 11, Foreground = new SolidColorBrush(accent) },
                    BorderBrush = new SolidColorBrush(Color.FromArgb(0x90, accent.R, accent.G, accent.B)),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 0), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center,
                };
                var row = new DockPanel();
                DockPanel.SetDock(k, Dock.Left);
                row.Children.Add(k);
                row.Children.Add(new TextBlock { Text = text.ToUpperInvariant(), FontWeight = FontWeight.Bold, LetterSpacing = 0.3, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                return new Button
                {
                    Content = row, Width = 140, Padding = new Thickness(12, 9, 12, 5), FontSize = 12, Margin = new Thickness(8, 0, 0, 0),
                    HorizontalContentAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center,
                    CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Classes = { "led" }, Foreground = Brushes.White,
                };
            }
            var plus = Key("F9", "Log QSO +", Color.FromRgb(0x3F, 0xB9, 0x50));
            var del = Key("F10", "Verwerfen", Color.FromRgb(0xFF, 0xB0, 0x42));
            plus.Click += (_, _) => ContestLogNext();
            del.Click += (_, _) => ContestDiscard();
            ToolTip.SetTip(plus, "F9: QSO ins Contest-Logbuch, Nummer zählt weiter, Felder werden fürs nächste QSO geleert");
            ToolTip.SetTip(del, "F10: QSO nicht zustande gekommen – nichts geloggt, Felder geleert, die Nummer bleibt");
            _contestKeys = new StackPanel { Orientation = Orientation.Horizontal, Children = { plus, del } };

            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
            Add(g, sel, 0, 0); Add(g, keys, 0, 1); Add(g, _contestKeys, 0, 2);
            RefreshMacros();
            UpdateCqLook();
            return g;
        }

        private void RefreshMacros()
        {
            int bank = Math.Clamp(_s.MacroBank, 0, AppSettings.BankCount - 1);
            var accent = BankColor(bank);
            string call = (_call.Text ?? "").Trim().ToUpperInvariant();
            for (int i = 0; i < _macroButtons.Count; i++)
            {
                int k = bank * 8 + i;
                var m = k < _s.Macros.Count ? _s.Macros[k] : new Macro();
                string label = m.Label.Replace("{MYCALL}", _s.MyCall, StringComparison.OrdinalIgnoreCase).Replace("{CALL}", call.Length > 0 ? call : "CALL", StringComparison.OrdinalIgnoreCase);
                var key = new Border
                {
                    Child = new TextBlock { Text = $"F{i + 1}", FontFamily = Ui.Mono, FontSize = 11, Foreground = new SolidColorBrush(accent) },
                    BorderBrush = bank == 0 ? new SolidColorBrush(Color.FromRgb(0x6B, 0x45, 0x20)) : new SolidColorBrush(Color.FromArgb(0x90, accent.R, accent.G, accent.B)),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 0), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center,
                };
                var row = new DockPanel();
                DockPanel.SetDock(key, Dock.Left);
                row.Children.Add(key);
                row.Children.Add(new TextBlock { Text = label.ToUpperInvariant(), FontWeight = FontWeight.Bold, LetterSpacing = 0.3, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                _macroButtons[i].Content = row;
                _macroButtons[i].Foreground = Brushes.White;
                ToolTip.SetTip(_macroButtons[i], $"{BankName(bank)} · F{i + 1}: " + (string.IsNullOrWhiteSpace(m.Text) ? "(leer)" : m.Text.Trim().Replace("\n", " ↵ ")) + "\nStift oder Rechtsklick: bearbeiten · Strg + 1/2/3: Ebene" + (i == 0 ? " · Umschalt + F1: CQ-Automatik" : ""));
            }
            for (int i = 0; i < _bankButtons.Length; i++)
            {
                var b = _bankButtons[i];
                if (b == null) continue;
                bool on = i == bank;
                b.Background = on ? Ui.B(Ui.ButtonBg) : Brushes.Transparent;
                b.BorderBrush = on ? new SolidColorBrush(BankColor(i)) : Brushes.Transparent;
                b.Foreground = on ? Ui.B(Ui.Text) : new SolidColorBrush(Color.FromRgb(0x6E, 0x76, 0x81));
            }
            if (_contestBar != null) { _contestBar.IsVisible = _s.ContestMode; UpdateContestBar(); }
            if (_contestKeys != null) _contestKeys.IsVisible = _s.ContestMode;
            UpdateAssistMode();
        }

        private void RunMacro(int i)
        {
            int k = Math.Clamp(_s.MacroBank, 0, AppSettings.BankCount - 1) * 8 + i;
            if (i < 0 || i > 7 || k >= _s.Macros.Count) return;
            string t = Expand(_s.Macros[k].Text);
            if (t.Trim().Length == 0) return;
            if (!TxAllowed()) return;
            CqOtherSend(k);
            _ = _st.SendAsync(t);
        }

        private void SetBank(int bank)
        {
            bank = Math.Clamp(bank, 0, AppSettings.BankCount - 1);
            if (bank == _s.MacroBank) return;
            _s.MacroBank = bank;
            try { _s.Save(); } catch { }
            if (_s.ContestMode) EnsureContest();
            if (_cq.Active && !CqAllowedHere) _cq.Stop(Rtty.Tx.CqRepeat.StopReason.User);
            RefreshMacros();
            UpdateCqLook();
            UpdateQso();
            _text.AddInfo("· " + BankName(bank));
        }

        // ================================================================ QSO-Assistent

        private void UpdateAssistMode()
        {
            if (_exchField == null) return;
            bool c = _s.ContestMode;
            _exchField.IsVisible = c;
            _nameField.IsVisible = !c;
            _qthField.IsVisible = !c;
        }

        private void ClearQsoFields()
        {
            _call.Text = ""; _name.Text = ""; _qth.Text = ""; _exch.Text = ""; _rstS.Text = "599"; _rstR.Text = "599";
            ResetAutoFill();
            UpdateQso();
        }

        // ================================================================ Contest-Leiste

        private Control BuildContestBar()
        {
            _cTitle = new TextBlock { FontSize = 12, Foreground = Ui.B(Ui.Text), VerticalAlignment = VerticalAlignment.Center };
            _cExch = new TextBlock { FontFamily = Ui.Mono, FontSize = 13, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
            _cCount = new TextBlock { FontSize = 12, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center };
            _cNr = new NumericUpDown { Minimum = 1, Maximum = 99999, Increment = 1, FormatString = "000", Width = 64, MinWidth = 64, MinHeight = 24, Padding = new Thickness(4, 0), ShowButtonSpinner = false, FontFamily = Ui.Mono, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _cNr.ValueChanged += (_, _) =>
            {
                if (_cNrUpdating) return;
                _s.ContestNr = (int)(_cNr.Value ?? 1);
                try { _s.Save(); } catch { }
                UpdateContestBar();
            };
            ToolTip.SetTip(_cNr, "Nächste laufende Nummer: von Hand änderbar (Mausrad, Pfeiltasten), steigt mit jedem geloggten QSO");
            var log = new Button { Content = "Contest-Logbuch", FontSize = 11, Padding = new Thickness(9, 2), MinHeight = 0 };
            log.Click += async (_, _) =>
            {
                EnsureContest();
                await DimFor(new ContestLogWindow(_s, _contest!)).ShowDialog(this);
                try { _s.Save(); } catch { }
                _contest = null;
                EnsureContest();
            };
            var label = new TextBlock { Text = "CONTEST", FontWeight = FontWeight.Bold, FontSize = 11, LetterSpacing = 1, Foreground = new SolidColorBrush(Color.FromRgb(0xD2, 0xA8, 0xFF)), VerticalAlignment = VerticalAlignment.Center };
            TextBlock L(string t) => new() { Text = t, FontSize = 12, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            row.Children.AddRange(new Control[] { label, _cTitle, L("Nächste Nr."), _cNr, L("Austausch"), _cExch, _cCount });
            var dock = new DockPanel();
            DockPanel.SetDock(log, Dock.Right);
            dock.Children.Add(log); dock.Children.Add(row);
            _contestBar = new Border
            {
                Child = dock, Background = new SolidColorBrush(Color.FromRgb(0x1C, 0x15, 0x30)), BorderBrush = new SolidColorBrush(Color.FromRgb(0x89, 0x57, 0xE5)),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Padding = new Thickness(12, 4), Margin = new Thickness(0, 0, 0, 8), IsVisible = _s.ContestMode,
            };
            if (_s.ContestMode) EnsureContest();
            return _contestBar;
        }

        private void UpdateContestBar()
        {
            if (_contestBar == null || !_contestBar.IsVisible) return;
            _cTitle.Text = string.IsNullOrWhiteSpace(_s.ContestTitle) ? _s.ContestId : _s.ContestTitle;
            _cNrUpdating = true;
            if ((int)(_cNr.Value ?? 0) != _s.ContestNr) _cNr.Value = _s.ContestNr;
            _cNrUpdating = false;
            _cNr.IsEnabled = _s.ExchNr;
            _cExch.Text = "599 " + string.Join(' ', _s.ExchangeParts());
            int n = _contest?.Qsos.Count ?? 0;
            _cCount.Text = $"Log: {n} QSOs" + (_contest != null && n > 0 ? $" · {_contest.RatePerHour(DateTime.UtcNow)}/h" : "");
        }

        /// <summary>Contest-Datei öffnen oder neu anlegen (Dokumente › RTTY-FT991A › Contest › KENNUNG_Datum.adi).</summary>
        private void EnsureContest()
        {
            if (string.IsNullOrWhiteSpace(_s.ContestFile))
            {
                _s.ContestFile = ContestLog.NewPath(_s.ContestId, DateTime.UtcNow);
                try { _s.Save(); } catch { }
            }
            if (_contest == null || _contest.Path != _s.ContestFile) _contest = ContestLog.Load(_s.ContestFile);
            UpdateContestBar();
        }

        /// <summary>Contest-QSO speichern (auch ins normale Logbuch), Nummer weiterzählen, Felder leeren.</summary>
        private void LogContest(string call)
        {
            EnsureContest();
            var now = DateTime.UtcNow;
            int nr = _s.ContestNr;
            string sent = string.Join(' ', _s.ExchangeParts(now));
            string rcvd = (_exch.Text ?? "").Trim().ToUpperInvariant();
            long hz = _st.Rig.FreqA;
            var cq = new ContestQso(now, hz, call, _rstS.Text ?? "599", sent, _rstR.Text ?? "599", rcvd, _s.ExchNr ? nr : 0);
            bool dupe = _contest!.IsDupe(call, hz);
            try
            {
                _contest.Add(cq, _s.MyCall, _s.ContestId);
                var q = new Qso
                {
                    Call = call, StartUtc = _qsoStart, EndUtc = now, FrequencyHz = hz, Mode = "RTTY", RstSent = cq.RstSent, RstRcvd = cq.RstRcvd,
                    StationCall = _s.MyCall, SerialSent = _s.ExchNr ? nr.ToString(CultureInfo.InvariantCulture) : "", Comment = $"{_s.ContestId} {sent} / {rcvd}".Trim(),
                };
                MainLog.Add(q);
                UpdateRecentLink(); _assistCall = "";
                _ = UploadQsoAsync(q);
                _logbook?.Reload();
            }
            catch (Exception ex) { _text.AddInfo("· Contest-Log: " + ex.Message); return; }
            _cq.Stop(Rtty.Tx.CqRepeat.StopReason.Logged);
            _st.Corrector.ClearSession(); UpdateCallChips();
            if (_s.ExchNr) _s.ContestNr = nr + 1;
            try { _s.Save(); } catch { }
            _logCalls.Add(call);
            _st.Corrector.KnownCalls.Add(call);
            _text.AddInfo($"· Contest: {call} geloggt, Nr. {nr:000} gesendet, erhalten „{rcvd}“" + (dupe ? " (DOPPELT)" : ""));
            ClearQsoFields();
            UpdateContestBar();
        }

        /// <summary>F9 · Log QSO +.</summary>
        private void ContestLogNext()
        {
            if (!_s.ContestMode) return;
            string c = (_call.Text ?? "").Trim().ToUpperInvariant();
            if (c.Length < 3) { _text.AddInfo("· Rufzeichen fehlt"); return; }
            LogContest(c);
        }

        /// <summary>F10 · Verwerfen: nichts loggen, Felder leeren, die Nummer bleibt.</summary>
        private void ContestDiscard()
        {
            if (!_s.ContestMode) return;
            string c = (_call.Text ?? "").Trim();
            ClearQsoFields();
            _text.AddInfo($"· {c} verworfen – Nr. {_s.ContestNr:000} bleibt frei".Replace("·  verworfen", "· verworfen"));
        }
    }
}
