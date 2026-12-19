// RTTY · FT-991A Edition · DA6NEL — Contest-Logbuch: Liste, Löschen, Cabrillo- und ADIF-Export, neuer Contest
// Aufbau nach CWKey FT-991A Edition 0.9.9 (ContestLogWindow.cs)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Rtty.Logging;
using Rtty.Settings;

namespace Rtty.App
{
    public sealed class ContestLogWindow : Window
    {
        private readonly AppSettings _s;
        private ContestLog _log;
        private readonly ListBox _list = new() { FontFamily = Ui.Mono, FontSize = 13, SelectionMode = SelectionMode.Multiple, Background = Ui.B(Ui.Panel) };
        private readonly TextBlock _info = new() { FontSize = 12, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center };
        private readonly ComboBox _preset = new() { MinWidth = 260 };
        private readonly TextBox _power = Ui.Input("LOW", "LOW / HIGH / QRP", 13), _name = Ui.Input("", "Vor- und Nachname", 13), _email = Ui.Input("", "E-Mail", 13);

        public ContestLogWindow(AppSettings s, ContestLog log)
        {
            _s = s; _log = log;
            Title = "Contest-Logbuch · " + (string.IsNullOrWhiteSpace(s.ContestTitle) ? s.ContestId : s.ContestTitle);
            Width = 960; Height = 640;
            Background = Ui.B(Ui.Bg);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            _preset.ItemsSource = ContestPreset.All.Select(p => p.Title).ToList();
            _preset.SelectedIndex = Math.Max(0, ContestPreset.All.ToList().FindIndex(p => p.Key == s.ContestPreset));
            _power.Text = s.ContestPower; _name.Text = s.ContestFullName; _email.Text = s.ContestEmail;
            _power.Width = 90; _name.Width = 200; _email.Width = 220;

            var del = Ui.Btn("Markierte löschen");
            del.Click += (_, _) =>
            {
                var sel = _list.SelectedItems?.OfType<ListBoxItem>().Select(i => (ContestQso)i.Tag!).ToList() ?? new List<ContestQso>();
                if (sel.Count == 0) return;
                _log.Remove(sel, _s.MyCall, _s.ContestId);
                Fill();
            };
            var cab = Ui.Btn("Cabrillo exportieren", primary: true);
            cab.Click += async (_, _) => await Export(cabrillo: true);
            var adi = Ui.Btn("ADIF exportieren");
            adi.Click += async (_, _) => await Export(cabrillo: false);
            var neu = Ui.Btn("Neuer Contest");
            ToolTip.SetTip(neu, "Gewählte Vorlage übernehmen: neue Datei, Nummer beginnt bei 001 (das bisherige Log bleibt gespeichert)");
            neu.Click += (_, _) =>
            {
                var p = ContestPreset.All[Math.Max(0, _preset.SelectedIndex)];
                SaveHeader();
                _s.ApplyPreset(p);
                _s.ContestFile = ContestLog.NewPath(_s.ContestId, DateTime.UtcNow);
                _log = ContestLog.Load(_s.ContestFile);
                Title = "Contest-Logbuch · " + _s.ContestTitle;
                Fill();
            };
            var folder = Ui.Btn("Ordner öffnen");
            folder.Click += (_, _) =>
            {
                try { Directory.CreateDirectory(ContestLog.Folder); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ContestLog.Folder) { UseShellExecute = true }); } catch { }
            };

            TextBlock L(string t) => new() { Text = t, FontSize = 12, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center };
            var top = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 8),
                Children = { L("Contest"), _preset, neu, L("Leistung"), _power, L("Name"), _name, L("E-Mail"), _email },
            };
            var bottom = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { folder, del, adi, cab } };
            DockPanel.SetDock(btns, Dock.Right);
            bottom.Children.Add(btns); bottom.Children.Add(_info);
            var head = new TextBlock { FontFamily = Ui.Mono, FontSize = 12, Foreground = Ui.B(Ui.Faint), Margin = new Thickness(12, 0, 0, 4), Text = Line("UTC", "kHz", "Rufzeichen", "RST", "gesendet", "RST", "erhalten", "") };
            var dock = new DockPanel { Margin = new Thickness(14) };
            DockPanel.SetDock(top, Dock.Top); DockPanel.SetDock(head, Dock.Top); DockPanel.SetDock(bottom, Dock.Bottom);
            dock.Children.Add(top); dock.Children.Add(head); dock.Children.Add(bottom); dock.Children.Add(_list);
            Content = dock;
            Closing += (_, _) => SaveHeader();
            Fill();
        }

        private static string Line(string utc, string khz, string call, string rs, string sent, string rr, string rcvd, string dupe) =>
            $"{utc,-16} {khz,8}  {call,-12} {rs,-4} {sent,-14} {rr,-4} {rcvd,-14} {dupe}";

        private void Fill()
        {
            var items = new List<ListBoxItem>();
            var seen = new HashSet<string>();
            foreach (var q in _log.Qsos)
            {
                string key = AdifReader.Base(q.Call) + "|" + q.Band;
                bool dupe = !seen.Add(key);
                items.Add(new ListBoxItem
                {
                    Tag = q, Padding = new Thickness(8, 2),
                    Foreground = Ui.B(dupe ? Ui.Bad : Ui.Text),
                    Content = Line(q.Utc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), (q.FreqHz / 1000.0).ToString("0.0", CultureInfo.InvariantCulture),
                        q.Call, q.RstSent, (q.Nr > 0 ? "" : "") + q.ExchSent, q.RstRcvd, q.ExchRcvd, dupe ? "doppelt" : ""),
                });
            }
            _list.ItemsSource = items;
            _info.Text = $"{_log.Qsos.Count} QSOs · {_log.Qsos.Select(q => AdifReader.Base(q.Call) + q.Band).Distinct().Count()} ohne Doppelte · Datei: {_log.Path}";
        }

        private void SaveHeader()
        {
            _s.ContestPower = (_power.Text ?? "LOW").Trim().ToUpperInvariant();
            _s.ContestFullName = (_name.Text ?? "").Trim();
            _s.ContestEmail = (_email.Text ?? "").Trim();
        }

        private async System.Threading.Tasks.Task Export(bool cabrillo)
        {
            SaveHeader();
            string id = string.IsNullOrWhiteSpace(_s.ContestId) ? "CONTEST" : _s.ContestId;
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = cabrillo ? "Cabrillo speichern" : "ADIF speichern",
                SuggestedFileName = $"{_s.MyCall.ToUpperInvariant()}_{id}.{(cabrillo ? "log" : "adi")}",
                DefaultExtension = cabrillo ? "log" : "adi",
            });
            if (file == null) return;
            string text;
            if (cabrillo)
            {
                var bands = _log.Qsos.Select(q => q.Band).Distinct().ToList();
                var h = new CabrilloHeader
                {
                    Contest = id, Callsign = _s.MyCall.ToUpperInvariant(), Power = _s.ContestPower, Band = bands.Count == 1 ? bands[0].ToUpperInvariant() : "ALL",
                    Grid = _s.MyLocator.ToUpperInvariant(), Name = _s.ContestFullName, Email = _s.ContestEmail,
                    CreatedBy = "RTTY FT-991A Edition " + typeof(ContestLogWindow).Assembly.GetName().Version?.ToString(3),
                };
                int sentFields = Math.Max(1, (_s.ExchNr ? 1 : 0) + (_s.ExchZone ? 1 : 0) + (_s.ExchTime ? 1 : 0) + (_s.ExchText.Trim().Length > 0 ? 1 : 0));
                text = ContestLog.ToCabrillo(h, _log.Qsos, sentFields, Math.Max(1, _s.ContestRcvdFields));
            }
            else text = _log.ToAdif(_s.MyCall, id);
            await using var st = await file.OpenWriteAsync();
            if (st.CanSeek) st.SetLength(0);
            var bytes = new UTF8Encoding(false).GetBytes(text);
            await st.WriteAsync(bytes);
            _info.Text = "Gespeichert: " + file.Name;
        }
    }
}
