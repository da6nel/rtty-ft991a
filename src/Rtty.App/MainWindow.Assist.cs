// RTTY · FT-991A Edition · DA6NEL — Stationsdaten der Gegenstation im QSO-Assistenten (QRZ.com, Land, Entfernung,
// eigenes Log, Text), Rapportvorschlag und Erinnerung ans Loggen; im Contest die kompakte Kachel
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using QsoAssist;
using Rtty.Logging;
using Rtty.Rig;

namespace Rtty.App
{
    public sealed partial class MainWindow
    {
        private readonly QrzXml _qrzXml = new();
        private string? _assistCall;   // zuletzt nachgeschlagen („C:“ davor = im Contest); null = neu nachschlagen
        private readonly TextBlock _qTitle = Ui.Label("QSO-ASSISTENT");
        private readonly Border _entityBox = new() { CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Padding = new Thickness(7, 2), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
        private readonly TextBlock _entity = new() { FontFamily = Ui.Mono, FontSize = 11 };
        private readonly TextBlock _dName = Val(), _dQth = Val(), _dGrid = Val(true), _dDist = Val(true);
        private readonly Grid _details = new() { ColumnDefinitions = new ColumnDefinitions("*,8,*"), RowDefinitions = new RowDefinitions("Auto,6,Auto"), IsVisible = false };
        private readonly TextBlock _qrzStatus = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap, IsVisible = false };

        private static TextBlock Val(bool mono = false) => new()
        {
            Text = "—", FontSize = mono ? 13 : 13.5, FontFamily = mono ? Ui.Mono : Ui.Sans, FontWeight = mono ? FontWeight.Bold : FontWeight.Normal,
            Foreground = Ui.B(Ui.Text), TextTrimming = TextTrimming.CharacterEllipsis,
        };

        /// <summary>Bausteine für den Assistenten (in BuildQso eingesetzt).</summary>
        private void BuildAssistParts()
        {
            _entityBox.Child = _entity;
            _entityBox.BorderBrush = Ui.B(Ui.Border2);
            _entity.Foreground = Ui.B(Ui.Dim);
            static StackPanel Cell(string label, TextBlock v) => new() { Spacing = 1, Children = { Ui.Label(label), v } };
            void Put(Control c, int r, int col) { Grid.SetRow(c, r); Grid.SetColumn(c, col); _details.Children.Add(c); }
            Put(Cell("Name", _dName), 0, 0); Put(Cell("QTH", _dQth), 0, 2);
            Put(Cell("Locator", _dGrid), 2, 0); Put(Cell("km · Richtung", _dDist), 2, 2);
        }

        private QsoAssistant _assist = null!;
        private Border? _contestCard;
        // Entfernung ohne Locator im Feld: aus den QRZ-Daten oder grob bis zur Landesmitte
        private string? _wayRough;

        private static string Or599(string? rst) => string.IsNullOrWhiteSpace(rst) ? "599" : rst.Trim();
        /// <summary>Der eigene Rapport für {RST} und das Logbuch.</summary>
        private string RstToSend => Or599(_s.ContestMode ? _rstS.Text : _assist.RstSent.Text);

        /// <summary>Gemeinsamer QSO-Assistent aus CWKey 0.9.13 (Ordner Assist), außerhalb des Contests.</summary>
        private void BuildAssist()
        {
            _assist = new QsoAssistant { Width = double.NaN };
            _assist.OpenQrz += c => OpenPath("https://www.qrz.com/db/" + Uri.EscapeDataString(c));
            _assist.OpenLog += () => OpenLogbook();
            _assist.OpenLogFor += c => OpenLogbook(MainLog.Base(c));
            _assist.LogRequested += LogQso;
            _assist.GridChanged += ShowWay;
            _assist.CallPicked += SetCall;
            UpdateRecentLink();
        }

        /// <summary>Locator fürs Log; Unlesbares bleibt draußen.</summary>
        private string GridToLog()
        {
            string g = (_assist.OpGrid.Text ?? "").Trim().ToUpperInvariant();
            return Locator.TryParse(g, out _, out _) ? g : "";
        }

        /// <summary>Entfernung und Richtung: genau mit dem Locator im Feld, sonst grob.</summary>
        private void ShowWay()
        {
            string g = (_assist.OpGrid.Text ?? "").Trim();
            _assist.SetWay(Locator.TryParse(g, out double la, out double lo) ? Dist(la, lo, false) : _wayRough);
        }

        /// <summary>Neues Rufzeichen: Land (cty.dat), frühere QSOs, dann QRZ.com im Hintergrund.</summary>
        private async void LookupStation(string call)
        {
            bool contest = _s.ContestMode;
            string key = (contest ? "C:" : "") + call;
            if (key == _assistCall) return;
            _assistCall = key;
            _qrzXml.SetLogin(_s.QrzUser.Length > 0 ? _s.QrzUser : _s.MyCall, _s.QrzPassword);
            bool qrzOn = _s.QrzLookupOn && _qrzXml.HasLogin;
            if (!contest) NewStation(call, qrzOn);
            _qTitle.Text = qrzOn ? "QSO-ASSISTENT · QRZ.COM" : "QSO-ASSISTENT";
            if (call.Length < 3)
            {
                _entityBox.IsVisible = false; _details.IsVisible = false; _qrzStatus.IsVisible = false;
                return;
            }
            var ent = _st.Cty?.Lookup(call);
            _entityBox.IsVisible = ent != null;
            _entity.Text = ent == null ? "" : $"{ent.Prefix} · {ent.Continent}";
            string? zones = ent == null ? null : $"{ent.Name} · CQ {ent.CqZone} · ITU {ent.ItuZone}";
            ToolTip.SetTip(_entityBox, zones);

            // ohne QRZ: Land und grobe Entfernung bis zur Landesmitte
            string? dist = ent != null && (ent.Lat != 0 || ent.Lon != 0) ? Dist(ent.Lat, ent.Lon, approx: true) : null;
            SetDetails(null, ent?.Name, null, dist);
            _details.IsVisible = true;
            if (!contest)
            {
                var before = MainLog.Before(call);
                string band = PrettyBand(Adif.Band(_st.Rig.FreqA));
                _assist.SetCall(call, ent == null ? null : $"{ent.Prefix} · {ent.Continent}", qrzOn, before.Select(e => PrettyBand(e.Band)).Where(b => b.Length > 0).ToList(), band.Length > 0 ? band : null,
                    ent?.Name, before.Count > 0 ? before[0].Utc : null, before.Count > 0 ? PrettyBand(before[0].Band) : null);
                var known = MainLog.Known(call);
                _assist.Fill(FieldSource.Log, known.Name, known.Qth, known.Grid);
                _wayRough = dist;
                ShowWay();
                FillHeard();
            }
            if (!_s.QrzLookupOn) { QrzStatus(null, true); return; }   // bewusst ausgeschaltet: kein Hinweis
            if (!_qrzXml.HasLogin) { QrzStatus("QRZ.com: Benutzername und Passwort fehlen (⚙ › Logbuch)", false); return; }
            QrzStatus("QRZ.com: wird abgefragt …", true);
            var info = await _qrzXml.LookupAsync(call);
            if (key != _assistCall) return;   // inzwischen ein anderes Rufzeichen
            if (info == null)
            {
                if (_qrzXml.LastError.Length > 0) Program.LogToFile("QRZ XML: " + _qrzXml.LastError);
                QrzStatus("QRZ.com: " + (_qrzXml.LastError.Length > 0 ? _qrzXml.LastError : "keine Daten"), false);
                return;
            }
            // geladen: im Assistenten steht „QRZ.com“ über den Feldern, eine eigene Zeile braucht dort nur der Fehler
            QrzStatus(info.Name.Length > 0 ? (contest ? "QRZ.com: Name, QTH und Locator geladen" : null)
                : "QRZ.com: " + (_qrzXml.LastError.Length > 0 ? _qrzXml.LastError : "kein Name geliefert (XML-Abo?)"), info.Name.Length > 0);
            string? d2 = Locator.TryParse(info.Grid, out double la, out double lo) ? Dist(la, lo, false)
                : info.Lat != 0 || info.Lon != 0 ? Dist(info.Lat, info.Lon, false) : dist;
            SetDetails(info.Name, info.Qth.Length > 0 ? info.Qth : ent?.Name, info.Grid, d2);
            if (contest) return;
            // was die Station selbst gegeben hat oder im eigenen Log steht, geht vor
            string grid = (info.Grid ?? "").Trim().ToUpperInvariant();
            _assist.Fill(FieldSource.Qrz, QrzXml.FirstName(info.Name), info.Qth.Trim(), QsoFacts.IsGrid(grid) ? grid : null);
            _wayRough = d2;
            ShowWay();
        }

        // ---------------------------------------------------------------- Gehörtes, Rapportvorschlag, Erinnerung ans Loggen

        private string _station = "";
        private bool _sentToCall, _byeHeard, _byeSent;
        private readonly System.Text.StringBuilder _txEcho = new(), _sinceTx = new();
        private readonly List<(DateTime utc, double dbm, double snr)> _signal = new();

        /// <summary>Anderes Rufzeichen im Feld oder Feld leer: Rapport, Gehörtes und Erinnerung der vorigen Station gelten nicht mehr.</summary>
        private void NewStation(string call, bool qrzOn)
        {
            if (call.Length > 0 && call == _station) return;
            // wird das Rufzeichen gerade getippt (DL1A → DL1AB), bleibt ein vorher eingetragener Rapport stehen
            bool typing = _station.Length > 0 && call.Length > 0 && (call.StartsWith(_station, StringComparison.Ordinal) || _station.StartsWith(call, StringComparison.Ordinal));
            string before = _station;
            _station = call;
            _sentToCall = _byeHeard = _byeSent = false;
            _sinceTx.Clear(); _signal.Clear();
            if (before.Length > 0 && !typing) _assist.RstSent.Text = "599";
            if (call.Length == 0) { _assist.Clear(qrzOn); return; }
            // Name und QTH aus dem Text nur, soweit sie von dieser Station sind
            string t = RttyFacts.Since(_rxRecent.ToString(), call);
            _rxRecent.Clear(); _rxRecent.Append(t);
        }

        private void AssistHeard(string text)
        {
            if (_station.Length < 3) return;
            if (_sentToCall)
            {
                _sinceTx.Append(text);
                if (_sinceTx.Length > 2000) _sinceTx.Remove(0, _sinceTx.Length - 2000);
                if (QsoFacts.Goodbye(RttyFacts.Prepare(_sinceTx.ToString()))) _byeHeard = true;
            }
            FillHeard();
        }

        private void FillHeard()
        {
            string t = RttyFacts.Prepare(_rxRecent.ToString());
            var own = new[] { _s.MyName, _s.MyCall };
            _assist.FillHeard(QsoFacts.Rst(t), QsoFacts.Name(t, own), QsoFacts.Qth(t, own), QsoFacts.Locator(t, _s.MyLocator));
        }

        private void AssistTxStarts()
        {
            _txEcho.Clear();
            // Zeilenende, damit der Empfang danach nicht an den Text davor angehängt wird
            if (_rxRecent.Length > 0 && _rxRecent[^1] != '\n') _rxRecent.Append('\n');
        }

        /// <summary>Eigene Sendung an die Station im Feld: Danach ist der Rapport gegeben, und 73 zählt als Ende des QSOs. CQ zählt nicht.</summary>
        private void AssistSent(string text)
        {
            if (_s.ContestMode || _station.Length < 3) return;
            _txEcho.Append(text);
            string t = _txEcho.ToString();
            if (t.Contains("CQ CQ", StringComparison.OrdinalIgnoreCase)) return;
            if (t.Trim().Length > 0) _sentToCall = true;
            if (QsoFacts.Rst(t) != null) _assist.EndSuggestion();
            if (QsoFacts.Goodbye(t)) _byeSent = true;
        }

        /// <summary>Zweimal je Sekunde; <paramref name="snr"/> ist NaN, solange der Decoder kein Signal hat.</summary>
        private void AssistTick(double snr)
        {
            var now = DateTime.UtcNow;
            var r = _st.Rig;
            bool sending = _st.Transmitting || r.Trx || _cq.Active;
            double dbm = r.Ready ? r.RxDbm : double.NaN;
            if (!sending && !double.IsNaN(dbm) && !double.IsNaN(snr)) _signal.Add((now, dbm, snr));
            _signal.RemoveAll(x => (now - x.utc).TotalSeconds > 12);
            // RTTY ist ein Dauerträger: der mittlere Wert ist das Signal
            if (_signal.Count >= 8 && _station.Length >= 3 && !_s.ContestMode)
                _assist.Suggest(RttyFacts.SuggestRst(Median(_signal.Select(x => x.dbm)), Median(_signal.Select(x => x.snr))));
            bool on = (_byeHeard || _byeSent) && !_s.ContestMode && _station.Length >= 3 && !sending;
            _assist.Remind(on ? _byeHeard : null);
            if (on == (_logBtn.Effect != null)) return;
            // LOG QSO leuchtet, solange das QSO noch nicht geloggt ist
            _logBtn.Effect = on ? new DropShadowEffect { Color = AssistLook.LogGlow, BlurRadius = 16, OffsetX = 0, OffsetY = 0, Opacity = 0.95 } : null;

            static double Median(IEnumerable<double> v) { var l = v.OrderBy(x => x).ToList(); return l[l.Count / 2]; }
        }

        private void QrzStatus(string? text, bool ok)
        {
            if (!_s.ContestMode) _assist.SetQrzStatus(text, ok);
            _qrzStatus.IsVisible = text != null;
            _qrzStatus.Text = text;
            _qrzStatus.Foreground = Ui.B(ok ? Ui.Faint : Ui.AmberText);
        }

        private void SetDetails(string? name, string? qth, string? grid, string? dist)
        {
            _dName.Text = string.IsNullOrWhiteSpace(name) ? "—" : name;
            _dQth.Text = string.IsNullOrWhiteSpace(qth) ? "—" : qth;
            _dGrid.Text = string.IsNullOrWhiteSpace(grid) ? "—" : grid;
            _dDist.Text = string.IsNullOrWhiteSpace(dist) ? "—" : dist;
            ToolTip.SetTip(_dName, _dName.Text); ToolTip.SetTip(_dQth, _dQth.Text);
        }

        /// <summary>Entfernung und Richtung vom eigenen Locator; null ohne eigenen Locator.</summary>
        private string? Dist(double lat, double lon, bool approx)
        {
            if (!Locator.TryParse(_s.MyLocator, out double myLat, out double myLon)) return null;
            var (km, deg) = Locator.DistanceBearing(myLat, myLon, lat, lon);
            return (approx ? "≈ " : "") + $"{km:0} km · {deg:0}°";
        }

        private static string PrettyBand(string adifBand)
        {
            string b = (adifBand ?? "").Trim().ToLowerInvariant();
            return b.EndsWith("m", StringComparison.Ordinal) && b.Length > 1 ? b[..^1] + " m" : b;
        }

        // ---- Letzte QSOs: Textlink unten im Assistenten, Klick öffnet eine Liste
        private void UpdateRecentLink()
        {
            var list = MainLog.Entries();
            _assist.SetRecent(list.Skip(Math.Max(0, list.Count - QsoAssistant.RecentMax)).Reverse().Select(e => (e.Utc, e.Call, PrettyBand(e.Band), "", true)));
        }
    }
}
