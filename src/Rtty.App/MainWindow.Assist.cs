// RTTY · FT-991A Edition · DA6NEL — Stationsdaten der Gegenstation im QSO-Assistenten (QRZ.com, Land, Entfernung,
// frühere QSOs), wie im QSO-Assistenten der CWKey FT-991A Edition
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Rtty.Logging;
using Rtty.Rig;

namespace Rtty.App
{
    public sealed partial class MainWindow
    {
        private readonly QrzXml _qrzXml = new();
        private string _assistCall = "";
        private string _qrzName = "", _qrzQth = "";
        private readonly TextBlock _qTitle = Ui.Label("QSO-ASSISTENT");
        private readonly Border _entityBox = new() { CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Padding = new Thickness(7, 2), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
        private readonly TextBlock _entity = new() { FontFamily = Ui.Mono, FontSize = 11 };
        private readonly WrapPanel _badges = new() { Orientation = Orientation.Horizontal };
        private readonly TextBlock _dName = Val(), _dQth = Val(), _dGrid = Val(true), _dDist = Val(true);
        private readonly Grid _details = new() { ColumnDefinitions = new ColumnDefinitions("*,8,*"), RowDefinitions = new RowDefinitions("Auto,6,Auto"), IsVisible = false };
        private readonly TextBlock _qrzStatus = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap, IsVisible = false };
        private readonly Button _recentLink = new() { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), FontSize = 12, Foreground = Ui.B(Ui.AmberText), HorizontalAlignment = HorizontalAlignment.Left };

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
            _recentLink.Click += (_, _) => ShowRecent();
            _recentLink.Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
            UpdateRecentLink();
        }

        /// <summary>Neues Rufzeichen im Assistenten: Land (cty.dat), frühere QSOs, dann QRZ.com im Hintergrund.</summary>
        private async void LookupStation(string call)
        {
            if (call == _assistCall) return;
            _assistCall = call;
            // von QRZ.com eingetragenen Namen/QTH des vorigen Rufzeichens wieder leeren (von Hand Geschriebenes bleibt)
            foreach (var (box, v) in new[] { (_name, _qrzName), (_qth, _qrzQth) })
                if (v.Length > 0 && (box.Text ?? "").Trim() == v) { box.Text = ""; ToolTip.SetTip(box, null); }
            _qrzName = _qrzQth = "";
            _qrzXml.SetLogin(_s.QrzUser.Length > 0 ? _s.QrzUser : _s.MyCall, _s.QrzPassword);
            bool qrzOn = _s.QrzLookupOn && _qrzXml.HasLogin;
            _qTitle.Text = qrzOn ? "QSO-ASSISTENT · QRZ.COM" : "QSO-ASSISTENT";
            _badges.Children.Clear();
            if (call.Length < 3)
            {
                _entityBox.IsVisible = false; _details.IsVisible = false; _qrzStatus.IsVisible = false;
                return;
            }
            var ent = _st.Cty?.Lookup(call);
            _entityBox.IsVisible = ent != null;
            _entity.Text = ent == null ? "" : $"{ent.Prefix} · {ent.Continent}";
            ToolTip.SetTip(_entityBox, ent == null ? null : $"{ent.Name} · CQ {ent.CqZone} · ITU {ent.ItuZone}");

            // frühere QSOs: „Neu auf 80 m“, „Erstes QSO“ bzw. „Schon gearbeitet: 3× (80m, 40m)“
            var worked = MainLog.Worked(call);
            var bands = worked.Select(e => PrettyBand(e.Band)).Where(b => b.Length > 0).Distinct().ToList();
            string band = PrettyBand(Adif.Band(_st.Rig.FreqA));
            if (!_s.ContestMode)
            {
                if (band.Length > 0 && !bands.Contains(band)) _badges.Children.Add(Badge($"Neu auf {band}", Color.Parse("#3A2810"), Ui.AmberText, null));
                _badges.Children.Add(worked.Count == 0 ? Badge("Erstes QSO", Ui.Btn2, Ui.Text, Ui.Border2)
                    : Badge($"Schon gearbeitet: {worked.Count}× ({string.Join(", ", bands)})", Ui.Btn2, Ui.Text, Ui.Border2));
            }

            // ohne QRZ: Land und grobe Entfernung bis zur Landesmitte
            string? dist = ent != null && (ent.Lat != 0 || ent.Lon != 0) ? Dist(ent.Lat, ent.Lon, approx: true) : null;
            SetDetails(null, ent?.Name, null, dist);
            _details.IsVisible = true;
            if (!_s.QrzLookupOn) { _qrzStatus.IsVisible = false; return; }   // bewusst ausgeschaltet: kein Hinweis
            if (!_qrzXml.HasLogin) { QrzStatus("QRZ.com: Benutzername und Passwort fehlen (⚙ › Logbuch)", false); return; }
            QrzStatus("QRZ.com: wird abgefragt …", true);
            var info = await _qrzXml.LookupAsync(call);
            if (call != _assistCall) return;   // inzwischen ein anderes Rufzeichen
            if (info == null)
            {
                if (_qrzXml.LastError.Length > 0) Program.LogToFile("QRZ XML: " + _qrzXml.LastError);
                QrzStatus("QRZ.com: " + (_qrzXml.LastError.Length > 0 ? _qrzXml.LastError : "keine Daten"), false);
                return;
            }
            QrzStatus(info.Name.Length > 0 ? "QRZ.com: Name, QTH und Locator geladen"
                : "QRZ.com: " + (_qrzXml.LastError.Length > 0 ? _qrzXml.LastError : "kein Name geliefert (XML-Abo?)"), info.Name.Length > 0);
            string? d2 = Locator.TryParse(info.Grid, out double la, out double lo) ? Dist(la, lo, false)
                : info.Lat != 0 || info.Lon != 0 ? Dist(info.Lat, info.Lon, false) : dist;
            SetDetails(info.Name, info.Qth.Length > 0 ? info.Qth : ent?.Name, info.Grid, d2);
            // Name und QTH fürs Log nur in leere Felder (was der Text liefert, hat Vorrang und ist grün umrandet)
            if (!_s.ContestMode)
            {
                string first = QrzXml.FirstName(info.Name);
                if (first.Length > 0 && string.IsNullOrWhiteSpace(_name.Text)) { _name.Text = _qrzName = first; ToolTip.SetTip(_name, "Von QRZ.com"); }
                if (info.Qth.Length > 0 && string.IsNullOrWhiteSpace(_qth.Text)) { _qth.Text = _qrzQth = info.Qth.Trim(); ToolTip.SetTip(_qth, "Von QRZ.com"); }
            }
        }

        private void QrzStatus(string text, bool ok)
        {
            _qrzStatus.Text = text;
            _qrzStatus.Foreground = Ui.B(ok ? Ui.Faint : Ui.AmberText);
            _qrzStatus.IsVisible = true;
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

        private static Border Badge(string text, Color bg, Color fg, Color? line) => new()
        {
            Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Ui.B(fg) },
            Background = Ui.B(bg), BorderBrush = line is { } l ? Ui.B(l) : null, BorderThickness = new Thickness(line == null ? 0 : 1), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(9, 2), Margin = new Thickness(0, 0, 6, 4),
        };

        // ---- Letzte QSOs: Textlink unten im Assistenten, Klick öffnet eine Liste (wie CWKey)
        private const int RecentMax = 10;

        private void UpdateRecentLink()
        {
            var list = MainLog.Entries();
            int n = Math.Min(RecentMax, list.Count);
            _recentLink.Content = n == 0 ? "Letzte QSOs ›" : $"Letzte QSOs ({n}) · zuletzt {list[^1].Call} ›";
        }

        private void ShowRecent()
        {
            var list = MainLog.Entries();
            var rows = new StackPanel { Spacing = 0, Width = 230 };
            if (list.Count == 0) rows.Children.Add(new TextBlock { Text = "Noch keine QSOs im Logbuch", FontSize = 12, Foreground = Ui.B(Ui.Faint) });
            foreach (var e in list.Skip(Math.Max(0, list.Count - RecentMax)).Reverse())
            {
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions("44,*,Auto"), Height = 22 };
                string t = e.Utc == DateTime.MinValue ? "" : e.Utc.ToString("HH:mm", CultureInfo.InvariantCulture);
                var tt = new TextBlock { Text = t, FontFamily = Ui.Mono, FontSize = 11, Foreground = Ui.B(Ui.Faint), VerticalAlignment = VerticalAlignment.Center };
                var cc = new TextBlock { Text = e.Call, FontFamily = Ui.Mono, FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Ui.B(Ui.Text), VerticalAlignment = VerticalAlignment.Center };
                var bb = new TextBlock { Text = PrettyBand(e.Band).Replace(" ", ""), FontFamily = Ui.Mono, FontSize = 11, Foreground = Ui.B(Ui.Faint), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(cc, 1); Grid.SetColumn(bb, 2);
                g.Children.Add(tt); g.Children.Add(cc); g.Children.Add(bb);
                var row = new Border { Child = g, BorderBrush = Ui.B(Ui.Border), BorderThickness = new Thickness(0, 0, 0, 1), Background = Brushes.Transparent, Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) };
                string call = e.Call;
                row.PointerPressed += (_, _) => SetCall(call);
                ToolTip.SetTip(row, "Klick: Rufzeichen übernehmen");
                rows.Children.Add(row);
            }
            var fly = new Flyout { Content = new StackPanel { Spacing = 6, Children = { Ui.Label("LETZTE QSOS"), rows } }, Placement = PlacementMode.TopEdgeAlignedLeft };
            fly.ShowAt(_recentLink);
        }
    }
}
