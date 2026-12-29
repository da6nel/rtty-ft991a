// RTTY · FT-991A Edition · DA6NEL — Aktion mit Sonderstationen (z. B. WWA 01/2027):
// Alarmleiste über dem Wasserfall (nur optisch, kein Ton) und Fenster mit allen gemeldeten Stationen.
// Quellen: Reverse Beacon Network, eigener DX-Cluster, eigener Decoder. Punkte nur vorläufig aus dem eigenen Log.
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Globalization;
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
        private sealed class AwardSeen
        {
            public string Call = "", Country = "", Source = "";
            public long Hz;
            public DateTime Utc, FirstOpenUtc;
        }

        private AwardAction _award = AwardAction.WwaJan2027();
        private readonly Dictionary<string, AwardSeen> _awardSeen = new(StringComparer.OrdinalIgnoreCase);
        private readonly StringBuilder _awardHeard = new();
        private Border? _awardBar;
        private TextBlock? _awardName, _awardAlert, _awardInfo;
        private Border? _awardAlertBox;
        private AwardSeen? _awardShown;
        private AwardWindow? _awardWin;
        private static readonly TimeSpan AwardMaxAge = TimeSpan.FromMinutes(15);

        private static string AwardDir => System.IO.Path.Combine(Rtty.Settings.AppSettings.Folder, "Aktionen");
        private string _awardFile = "WWA-2027-01.json";
        private string AwardPath => System.IO.Path.Combine(AwardDir, _awardFile);

        /// <summary>Alle Aktionen im Ordner (Dateiname, Aktion).</summary>
        private static List<(string file, AwardAction a)> AwardAll()
        {
            var list = new List<(string, AwardAction)>();
            try
            {
                if (System.IO.Directory.Exists(AwardDir))
                    foreach (var f in System.IO.Directory.GetFiles(AwardDir, "*.json").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                        list.Add((System.IO.Path.GetFileName(f), AwardAction.Load(f)));
            }
            catch { }
            return list;
        }

        /// <summary>
        /// Aktion wählen: die gerade laufende, sonst die nächste innerhalb von 14 Tagen, sonst die zuletzt gewählte.
        /// So ist im Januar automatisch WWA 01 aktiv und im Juni die Juni-Aktion.
        /// </summary>
        private void AwardLoadAuto()
        {
            var all = AwardAll();
            if (all.Count == 0)
            {
                var d = AwardAction.WwaJan2027();
                try { d.Save(System.IO.Path.Combine(AwardDir, "WWA-2027-01.json")); } catch { }
                all.Add(("WWA-2027-01.json", d));
            }
            var now = DateTime.UtcNow;
            var pick = all.FirstOrDefault(x => x.a.IsRunning(now));
            if (pick.a == null) pick = all.Where(x => x.a.FromUtc > now && x.a.FromUtc <= now.AddDays(14)).OrderBy(x => x.a.FromUtc).FirstOrDefault();
            if (pick.a == null) pick = all.FirstOrDefault(x => string.Equals(x.file, _s.AwardFile, StringComparison.OrdinalIgnoreCase));
            if (pick.a == null) pick = all[0];
            AwardSelect(pick.file, pick.a);
        }

        private void AwardSelect(string file, AwardAction a)
        {
            _awardFile = file;
            _award = a;
            _awardSeen.Clear();
            // alte Liste (Platzhalter) gleich in der neuen Form speichern
            try { if (a.Format >= 1) a.Save(AwardPath); } catch { }
        }

        /// <summary>Alarmleiste bauen und die Aktion laden (einmal beim Start).</summary>
        private Control BuildAwardBar()
        {
            AwardLoadAuto();

            _awardName = new TextBlock { FontSize = 11, FontFamily = Ui.Mono, LetterSpacing = 1, Foreground = Ui.B(Ui.OnAmber), FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
            var nameBox = new Border { Child = _awardName, Background = Ui.B(Ui.Amber), CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 2), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            _awardAlert = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            _awardAlertBox = new Border { Child = _awardAlert, Background = Brushes.Transparent, CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 2), Cursor = new Cursor(StandardCursorType.Hand) };
            ToolTip.SetTip(_awardAlertBox, "Klick: Frequenz einstellen und Rufzeichen übernehmen");
            _awardAlertBox.PointerPressed += (_, e) => { if (e.GetCurrentPoint(_awardAlertBox).Properties.IsLeftButtonPressed && _awardShown != null) AwardGo(_awardShown.Call, _awardShown.Hz); };
            _awardInfo = new TextBlock { FontSize = 11, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 8, 0) };
            // im Stil der übrigen Knöpfe (Leuchtstrich oben, DA6NEL Mono), Schrift in Aktionsfarbe: hier sind Liste und Einstellungen
            var listBtn = new Button
            {
                Content = "Liste ›", Padding = new Thickness(10, 8, 10, 3), FontSize = 11, FontFamily = Ui.Mono,
                Foreground = Ui.B(Ui.AmberText), VerticalAlignment = VerticalAlignment.Center, Classes = { "led" },
            };
            ToolTip.SetTip(listBtn, "Stationen, Punkte, Einstellungen und Rufzeichenliste");
            listBtn.Click += (_, _) => OpenAwardWindow();
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            right.Children.Add(_awardInfo); right.Children.Add(listBtn);
            var dock = new DockPanel();
            DockPanel.SetDock(nameBox, Dock.Left); DockPanel.SetDock(right, Dock.Right);
            dock.Children.Add(nameBox); dock.Children.Add(right); dock.Children.Add(_awardAlertBox);
            _awardBar = new Border
            {
                Child = dock, Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(6, 4), CornerRadius = new CornerRadius(7),
                Background = Ui.B(Ui.Panel), BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(1), IsVisible = false,
            };
            return _awardBar;
        }

        private bool AwardAlarmOn(DateTime now) => _s.AwardOn && (_award.IsRunning(now) || _s.AwardPreview);

        /// <summary>Leiste zeigen, solange die Aktion läuft, im Vorab-Test oder in den 14 Tagen davor (als Ankündigung).</summary>
        private bool AwardBarVisible(DateTime now) => _s.AwardOn && (now <= _award.ToUtc && now >= _award.FromUtc.AddDays(-14) || _s.AwardPreview);

        /// <summary>Neuer Text der Gegenstationen (für „selbst gehört“).</summary>
        private void AwardHeardText(string t)
        {
            if (!_s.AwardOn || _st.Transmitting) return;
            _awardHeard.Append(t);
            if (_awardHeard.Length > 400) _awardHeard.Remove(0, _awardHeard.Length - 200);
        }

        private static readonly Regex AwardToken = new(@"[A-Z0-9/]{3,12}", RegexOptions.CultureInvariant);

        /// <summary>Spots sammeln, Leiste und Fenster aktualisieren (etwa alle 2 s aus dem Tick).</summary>
        private void AwardTick()
        {
            if (_awardBar == null) return;
            var now = DateTime.UtcNow;
            bool bar = AwardBarVisible(now);
            _awardBar.IsVisible = bar;
            bool alarm = AwardAlarmOn(now);
            StartRbn(alarm && _s.AwardRbn || DxActive && _s.DxAlertRbn);
            if (!bar && _awardWin == null) return;

            if (alarm)
            {
                // RBN und eigener Cluster: die gemerkten RTTY-Spots der letzten Minuten
                foreach (var (sp, src) in _awardSpots.Recent(now - AwardMaxAge))
                    if (src != "RBN" || _s.AwardRbn) AwardSpot(sp.Call, sp.FrequencyHz, sp.Utc, src);
                // selbst gehört: Rufzeichen der Liste im Text der Gegenstationen
                if (_awardHeard.Length > 0 && _st.Rig.FreqA > 0)
                {
                    string txt = _awardHeard.ToString().ToUpperInvariant();
                    _awardHeard.Clear();
                    foreach (Match m in AwardToken.Matches(txt))
                        if (_award.Match(m.Value) != null) AwardSpot(m.Value, AwardMarkHz(_st.Rig.FreqA), now, "gehört");
                }
            }
            foreach (var k in _awardSeen.Where(p => now - p.Value.Utc > AwardMaxAge).Select(p => p.Key).ToList()) _awardSeen.Remove(k);

            // heute (UTC) in RTTY gearbeitet: Rufzeichen + Band
            var all = MainLog.Entries();
            var today = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var counted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var q in all)
            {
                if (!string.Equals(q.Mode, "RTTY", StringComparison.OrdinalIgnoreCase)) continue;   // jede Betriebsart zählt für sich
                string band = q.Band;
                if (q.Utc.Date == now.Date) today.Add(MainLog.Base(q.Call) + "|" + band);
                if (_award.IsRunning(q.Utc) && _award.Bands.Contains(band, StringComparer.OrdinalIgnoreCase) && _award.Match(MainLog.Base(q.Call)) != null)
                    counted.Add(MainLog.Base(q.Call) + "|" + band + "|" + q.Utc.Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            }
            int pts = counted.Count * _award.PointsFor(_award.Modes.FirstOrDefault() ?? "RTTY");

            // Zeilen
            var rows = new List<AwardRow>();
            foreach (var s in _awardSeen.Values.OrderByDescending(x => x.Utc))
            {
                string band = Adif.Band(s.Hz);
                bool worked = today.Contains(MainLog.Base(s.Call) + "|" + band);
                var lc = License.Check(_s.LicenseClass, s.Hz);
                int state = !lc.Unset && !lc.Allowed ? 2 : worked ? 1 : 0;
                if (state == 0 && s.FirstOpenUtc == default) s.FirstOpenUtc = now;
                rows.Add(new AwardRow
                {
                    Call = s.Call, Country = s.Country, Hz = s.Hz, Freq = AwardKhz(s.Hz), Band = PrettyBand(band), Age = AwardAge(now - s.Utc), Source = s.Source,
                    Today = state == 2 ? $"nicht für Klasse {lc.ClassName}" : AwardTodayText(s.Call, today), State = state,
                });
            }
            // nicht gemeldete Stationen (für „alle zeigen“)
            foreach (var st in _award.Stations)
                if (!rows.Any(r => _award.Match(r.Call) == st))
                    rows.Add(new AwardRow { Call = st.Call, Country = st.Country, Today = st.Call.Contains('?') || st.Call.Contains('*') ? "" : AwardTodayText(st.Call, today), State = 3, Age = "—", Freq = "—" });
            rows = rows.OrderBy(r => r.State == 0 ? 0 : r.State == 1 ? 1 : r.State == 2 ? 2 : 3).ToList();

            // Leiste: neueste noch offene Station
            if (_awardName != null) _awardName.Text = _award.Name.ToUpperInvariant();
            int open = rows.Count(r => r.State == 0), active = rows.Count(r => r.State < 3);
            AwardSeen? best = _awardSeen.Values.Where(s => rows.Any(r => r.State == 0 && r.Call == s.Call && r.Hz == s.Hz)).OrderByDescending(s => s.FirstOpenUtc).ThenByDescending(s => s.Utc).FirstOrDefault();
            _awardShown = best;
            if (_awardAlert != null && _awardAlertBox != null)
            {
                if (!alarm)
                {
                    _awardAlert.Text = $"Beginnt am {_award.FromUtc:dd.MM.yyyy} um {_award.FromUtc:HH:mm} UTC – Liste und Einstellungen unter „Liste ›“";
                    _awardAlert.Foreground = Ui.B(Ui.Dim);
                    _awardAlertBox.Background = Brushes.Transparent;
                }
                else if (best != null)
                {
                    string band = PrettyBand(Adif.Band(best.Hz));
                    _awardAlert.Text = $"●  {best.Call}  ·  {best.Country}  ·  {AwardKhz(best.Hz)} kHz  ·  {band}  ·  {((now - best.Utc).TotalSeconds < 60 ? "gerade" : "vor " + AwardAge(now - best.Utc))}  ·  {best.Source}  —  "
                                       + $"heute auf {band} noch offen";
                    _awardAlert.Foreground = Ui.B(Ui.Ok);
                    bool fresh = (now - best.FirstOpenUtc).TotalSeconds < 60;
                    _awardAlertBox.Background = new SolidColorBrush(Color.FromArgb(fresh ? (byte)0x40 : (byte)0x1C, Ui.Ok.R, Ui.Ok.G, Ui.Ok.B));
                    _awardBar.BorderBrush = fresh ? Ui.B(Ui.LogEdge) : Ui.B(Ui.Border);
                }
                else
                {
                    _awardAlert.Text = active > 0
                        ? "Alle gemeldeten Stationen sind heute auf ihrem Band schon gearbeitet"
                        : "Gerade keine Station der Liste in RTTY gemeldet";
                    _awardAlert.Foreground = Ui.B(Ui.Dim);
                    _awardAlertBox.Background = Brushes.Transparent;
                    _awardBar.BorderBrush = Ui.B(Ui.Border);
                }
            }
            string ptsText = $"{pts} Punkte (vorläufig)";
            if (_awardInfo != null)
                _awardInfo.Text = alarm ? $"{open} offen · {active} aktiv · " + ptsText : ptsText;

            if (_awardWin != null)
            {
                int next = _award.Levels.FirstOrDefault(l => l > pts);
                int idx = _award.Levels.IndexOf(next);
                string reached = string.Join(", ", _award.Levels.Select((l, i) => (l, i)).Where(x => pts >= x.l).Select(x => (x.i < _award.LevelNames.Count ? _award.LevelNames[x.i] : x.l.ToString(CultureInfo.InvariantCulture)) + " ✓"));
                string head = $"{pts} Punkte vorläufig · {counted.Count} gültige QSOs"
                              + (reached.Length > 0 ? " · " + reached : "")
                              + (next > 0 ? ($" · {(idx >= 0 && idx < _award.LevelNames.Count ? _award.LevelNames[idx] : "nächste Stufe")} bei {next}") : "");
                double prog = next > 0 ? pts / (double)next : 1;
                _awardWin.Show(head, prog, rows);
            }
        }

        /// <summary>Ein RTTY-Spot: nur Stationen der Liste, nur die Bänder der Aktion. Je Band ein Eintrag (Stationen funken oft auf mehreren Bändern).</summary>
        private void AwardSpot(string call, long hz, DateTime utc, string source)
        {
            var st = _award.Match(call);
            if (st == null || hz <= 0) return;
            string band = Adif.Band(hz);
            if (!_award.Bands.Contains(band, StringComparer.OrdinalIgnoreCase)) return;
            string key = call.ToUpperInvariant() + "|" + band;
            if (_awardSeen.TryGetValue(key, out var old))
            {
                if (utc < old.Utc) return;
                old.Hz = hz; old.Utc = utc; old.Source = source;
                return;
            }
            _awardSeen[key] = new AwardSeen { Call = call.ToUpperInvariant(), Country = st.Country, Hz = hz, Utc = utc, Source = source };
        }

        // ---- Quellen: Reverse Beacon Network (Port 7000: CW und RTTY) und eigener Cluster, nur RTTY-Meldungen
        private readonly Rtty.Spots.RttySpots _awardSpots = new();
        private Rtty.Spots.ClusterClient? _rbn;

        private void StartRbn(bool on)
        {
            on = on && !string.IsNullOrWhiteSpace(_s.MyCall);
            if (on && _rbn != null && _rbn.Login == _s.MyCall) return;
            _rbn?.Dispose();
            _rbn = null;
            if (!on) return;
            _rbn = new Rtty.Spots.ClusterClient("telnet.reversebeacon.net", 7000, _s.MyCall) { MaxAge = AwardMaxAge };
            _rbn.SpotReceived += sp => _awardSpots.Add(sp, "RBN");
            _rbn.Start();
        }

        /// <summary>HF des Mark-Signals zur Anzeige des Geräts (DATA-LSB: Mark liegt um den Mark-Ton darunter).</summary>
        private long AwardMarkHz(long dial) => _water.Lsb ? dial - (long)_s.Mark : dial + (long)_s.Mark;

        private string AwardTodayText(string call, HashSet<string> today)
        {
            var sb = new StringBuilder();
            foreach (var b in _award.Bands)
            {
                bool w = today.Contains(MainLog.Base(call) + "|" + b.ToLowerInvariant());
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(b.TrimEnd('m', 'M')).Append(w ? "✓" : "·");
            }
            return sb.ToString();
        }

        private static string AwardKhz(long hz) => (hz / 1000.0).ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',');

        private static string AwardAge(TimeSpan t) => t.TotalSeconds < 60 ? "gerade" : $"{(int)t.TotalMinutes} min";

        /// <summary>QSY und Rufzeichen übernehmen: gemeldet wird die Mark-Frequenz, die Anzeige muss um den Mark-Ton darüber stehen.</summary>
        private async void AwardGo(string call, long hz)
        {
            try
            {
                if (_st.Transmitting) { _text.AddInfo("· Frequenzwechsel erst nach dem Senden"); return; }
                if (hz > 0)
                {
                    bool lsb = _water.Lsb;
                    if (_s.AutoDataLsb && _st.Rig.ModeCode != '8') { await _st.Rig.SetDataLsbAsync(); lsb = true; }
                    await _st.Rig.SetFreqAsync(lsb ? hz + (long)_s.Mark : hz - (long)_s.Mark);
                }
                // erst nach dem QSY, damit „Neu auf …“ im Assistenten das neue Band meint
                _assistCall = null;
                SetCall(call);
            }
            catch (Exception ex) { Program.LogToFile("Aktion QSY: " + ex.Message); }
        }

        private void AwardSave() { try { _s.Save(); } catch (Exception ex) { Program.LogToFile("Einstellungen speichern: " + ex.Message); } }

        private void ReopenAwardWindow(bool settingsTab)
        {
            var old = _awardWin;
            _awardWin = null;
            old?.Close();
            OpenAwardWindow();
            if (settingsTab) _awardWin?.ShowSettings();
        }

        private void OpenAwardWindow()
        {
            if (_awardWin != null) { _awardWin.Activate(); return; }
            var w = new AwardWindow(_award, _s, AwardAll().Select(x => (x.file, x.a.Name)).ToList(), _awardFile);
            w.RowChosen += r => AwardGo(r.Call, r.Hz);
            w.ActionChosen += file =>
            {
                var a = AwardAction.Load(System.IO.Path.Combine(AwardDir, file));
                _s.AwardFile = file; AwardSave();
                AwardSelect(file, a);
                ReopenAwardWindow(false);
            };
            w.NewAction += () =>
            {
                // Kopie der aktuellen Aktion als Vorlage (z. B. WWA im Juni): gleiche Liste und Regeln, Name und Zeitraum anpassen
                string json = System.Text.Json.JsonSerializer.Serialize(_award);
                var a = System.Text.Json.JsonSerializer.Deserialize<AwardAction>(json) ?? new AwardAction();
                a.Name = "Neue Aktion";
                a.Format = 1;
                string file = "Aktion-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".json";
                try { a.Save(System.IO.Path.Combine(AwardDir, file)); } catch (Exception ex) { Program.LogToFile("Aktion anlegen: " + ex.Message); return; }
                _s.AwardFile = file; AwardSave();
                AwardSelect(file, AwardAction.Load(System.IO.Path.Combine(AwardDir, file)));
                ReopenAwardWindow(true);
            };
            w.Saved += () =>
            {
                try { _award.Save(AwardPath); } catch (Exception ex) { Program.LogToFile("Aktion speichern: " + ex.Message); }
                _awardSeen.Clear();
                AwardSave();
                AwardTick();
            };
            w.Closed += (_, _) => { _awardWin = null; AwardSave(); };
            _awardWin = w;
            w.Show(this);
            AwardTick();
        }
    }
}
