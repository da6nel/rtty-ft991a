// RTTY · FT-991A Edition · DA6NEL — Einstellungen
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Rtty.Audio;
using Rtty.Settings;

namespace Rtty.App
{
    public sealed class SettingsWindow : Window
    {
        private static readonly NumberFormatInfo De = Rtty.Lang.De;
        private readonly AppSettings _s;

        private readonly TextBox _myCall, _myName, _myLoc;
        private readonly ComboBox _license, _link, _port, _baudCat, _audioIn, _audioOut, _baud, _shift;
        private readonly TextBox _rigHost, _rigPort, _mark, _power, _timeout;
        private readonly CheckBox _autoData, _afc, _rev, _uos, _deep, _deepLow, _ctx;
        private readonly Slider _txLevel;
        private readonly List<(TextBox label, TextBox text)> _macros = new();

        public SettingsWindow(AppSettings s)
        {
            _s = s;
            Title = "Einstellungen · RTTY FT-991A";
            Width = 720; Height = 620;
            Background = Ui.B(Ui.Bg);
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            // ---- Station
            _myCall = Ui.Input(s.MyCall, "Rufzeichen");
            _myName = Ui.Input(s.MyName, "Vorname");
            _myLoc = Ui.Input(s.MyLocator, "z. B. JO30");
            _license = Combo(new[] { "A", "E", "N" }, s.LicenseClass);
            var station = Form(
                ("Rufzeichen", _myCall), ("Name", _myName), ("Locator", _myLoc), ("Lizenzklasse", _license));

            // ---- Funkgerät
            _link = Combo(new[] { "CAT direkt (COM)", "Hamlib rigctld (TCP)", "Ohne Steuerung (nur Audio)" }, null);
            _link.SelectedIndex = (int)s.Link;
            var ports = SafePorts();
            if (!ports.Contains(s.CatPort)) ports.Insert(0, s.CatPort);
            _port = Combo(ports.ToArray(), s.CatPort);
            _baudCat = Combo(new[] { "4800", "9600", "19200", "38400" }, s.CatBaud.ToString());
            _rigHost = Ui.Input(s.RigctldHost);
            _rigPort = Ui.Input(s.RigctldPort.ToString());
            _autoData = Check("Automatisch auf DATA-LSB stellen", s.AutoDataLsb);
            var rig = Form(
                ("Verbindung", _link), ("COM-Port (Enhanced)", _port), ("CAT-Baudrate", _baudCat),
                ("rigctld Host", _rigHost), ("rigctld Port", _rigPort), ("", _autoData),
                ("", Hint("FT-991A Menü: 031 CAT RATE 38400 · 070 DATA IN SELECT REAR · 071 DATA PTT SELECT DAKY · 072 DATA PORT SELECT USB")));

            // ---- Audio
            _audioIn = Combo(Devices(AudioInput.InputDevices, s.AudioIn), s.AudioIn);
            _audioOut = Combo(Devices(AudioInput.OutputDevices, s.AudioOut), s.AudioOut);
            _txLevel = new Slider { Minimum = 0.01, Maximum = 1, Value = s.TxLevel, Width = 300 };
            var lvl = Ui.MonoText($"{s.TxLevel * 100:0} %", 14);
            _txLevel.PropertyChanged += (_, e) => { if (e.Property == Slider.ValueProperty) lvl.Text = $"{_txLevel.Value * 100:0} %"; };
            var lvlRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { _txLevel, lvl } };
            var audio = Form(
                ("Eingang (vom Funkgerät)", _audioIn), ("Ausgang (zum Funkgerät)", _audioOut), ("Sendepegel", lvlRow),
                ("", Hint("Pegel so wählen, dass die ALC beim Senden kaum ausschlägt.")));

            // ---- RTTY
            _mark = Ui.Input(s.Mark.ToString("0", De));
            _shift = Combo(new[] { "170", "200", "425", "850" }, s.Shift.ToString("0", De));
            _baud = Combo(new[] { "45,45", "50", "75", "100" }, s.Baud.ToString("0.##", De));
            _afc = Check("AFC (Nachführung)", s.Afc);
            _rev = Check("Reverse (Mark/Space vertauscht)", s.Reverse);
            _uos = Check("Unshift on Space (USOS)", s.UnshiftOnSpace);
            _deep = Check("KI-Decoder (DeepRTTY, nur 45,45 Bd / 170 Hz)", s.DeepDecoder);
            _deepLow = Check("KI-Decoder sparsam (weniger CPU, mehr Verzögerung)", s.DeepLowCpu);
            _ctx = Check("Kontextkorrektur (LTRS/FIGS, Rufzeichen, RST)", s.ContextCorrection);
            _power = Ui.Input(s.TxPowerW.ToString());
            _timeout = Ui.Input(s.TxTimeoutS.ToString());
            var rtty = Form(
                ("Mark-Ton (Hz)", _mark), ("Shift (Hz)", _shift), ("Baud", _baud),
                ("", _afc), ("", _rev), ("", _uos), ("", _deep), ("", _deepLow), ("", _ctx),
                ("Leistung (W)", _power), ("Sende-Zeitlimit (s)", _timeout));

            // ---- Makros
            var mac = new StackPanel { Spacing = 8 };
            mac.Children.Add(Hint("Platzhalter: {MYCALL} {CALL} {NAME} {MYNAME} {LOC}. Zeilenumbruch mit \\n oder Enter."));
            for (int i = 0; i < 8; i++)
            {
                var m = i < s.Macros.Count ? s.Macros[i] : new Macro();
                var l = Ui.Input(m.Label, $"F{i + 1}", 14); l.Width = 120;
                var t = Ui.Input(m.Text.Replace("\n", "\\n"), "Text", 14); t.MinWidth = 480;
                _macros.Add((l, t));
                mac.Children.Add(new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8,
                    Children = { Ui.MonoText($"F{i + 1}", 14, true, Ui.Dim), l, t },
                });
            }

            var tabs = new TabControl
            {
                Items =
                {
                    Tab("Station", station), Tab("Funkgerät", rig), Tab("Audio", audio),
                    Tab("RTTY", rtty), Tab("Makros", mac),
                },
            };

            var ok = Ui.Btn("Speichern", primary: true);
            var cancel = Ui.Btn("Abbrechen");
            ok.Click += (_, _) => { try { Close(Collect()); } catch (Exception ex) { Title = "Fehler: " + ex.Message; } };
            cancel.Click += (_, _) => Close(null);
            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(16), Children = { cancel, ok },
            };
            var dock = new DockPanel();
            DockPanel.SetDock(buttons, Dock.Bottom);
            dock.Children.Add(buttons);
            dock.Children.Add(tabs);
            Content = dock;
        }

        private AppSettings Collect()
        {
            var s = _s;
            s.MyCall = (_myCall.Text ?? "").Trim().ToUpperInvariant();
            s.MyName = (_myName.Text ?? "").Trim().ToUpperInvariant();
            s.MyLocator = (_myLoc.Text ?? "").Trim().ToUpperInvariant();
            s.LicenseClass = _license.SelectedItem as string ?? "A";
            s.Link = (CatLink)Math.Max(0, _link.SelectedIndex);
            s.CatPort = _port.SelectedItem as string ?? s.CatPort;
            s.CatBaud = int.TryParse(_baudCat.SelectedItem as string, out int cb) ? cb : 38400;
            s.RigctldHost = (_rigHost.Text ?? "127.0.0.1").Trim();
            s.RigctldPort = int.TryParse(_rigPort.Text, out int rp) ? rp : 4532;
            s.AutoDataLsb = _autoData.IsChecked == true;
            s.AudioIn = _audioIn.SelectedItem as string ?? s.AudioIn;
            s.AudioOut = _audioOut.SelectedItem as string ?? s.AudioOut;
            s.TxLevel = _txLevel.Value;
            s.Mark = Num(_mark.Text, s.Mark, 300, 3000);
            s.Shift = Num(_shift.SelectedItem as string, s.Shift, 50, 1000);
            s.Baud = Num(_baud.SelectedItem as string, s.Baud, 20, 300);
            s.Afc = _afc.IsChecked == true;
            s.Reverse = _rev.IsChecked == true;
            s.UnshiftOnSpace = _uos.IsChecked == true;
            s.DeepDecoder = _deep.IsChecked == true;
            s.DeepLowCpu = _deepLow.IsChecked == true;
            s.ContextCorrection = _ctx.IsChecked == true;
            s.TxPowerW = int.TryParse(_power.Text, out int pw) ? Math.Clamp(pw, 1, 100) : s.TxPowerW;
            s.TxTimeoutS = int.TryParse(_timeout.Text, out int to) ? Math.Clamp(to, 10, 900) : s.TxTimeoutS;
            s.Macros = _macros.Select(m => new Macro
            {
                Label = (m.label.Text ?? "").Trim(),
                Text = (m.text.Text ?? "").Replace("\\n", "\n"),
            }).ToList();
            return s;
        }

        private static double Num(string? t, double def, double min, double max)
        {
            if (double.TryParse((t ?? "").Replace('.', ','), NumberStyles.Float, De, out double v) && v >= min && v <= max) return v;
            return def;
        }

        private static List<string> SafePorts()
        {
            try { return SerialPort.GetPortNames().OrderBy(p => p.Length).ThenBy(p => p).ToList(); }
            catch { return new List<string>(); }
        }

        private static string[] Devices(Func<List<string>> list, string current)
        {
            List<string> d;
            try { d = list(); } catch { d = new List<string>(); }
            if (!string.IsNullOrEmpty(current) && !d.Contains(current)) d.Insert(0, current);
            return d.ToArray();
        }

        private static ComboBox Combo(string[] items, string? selected)
        {
            var c = new ComboBox { ItemsSource = items, MinWidth = 300, FontFamily = Ui.Mono };
            if (selected != null) c.SelectedItem = items.FirstOrDefault(i => i == selected);
            if (c.SelectedIndex < 0 && items.Length > 0) c.SelectedIndex = 0;
            return c;
        }

        private static CheckBox Check(string text, bool on) => new() { Content = text, IsChecked = on, Foreground = Ui.B(Ui.Text) };

        private static TextBlock Hint(string text) => new()
        {
            Text = text, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Faint), FontSize = 12, MaxWidth = 480,
        };

        private static Control Form(params (string label, Control c)[] rows)
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("200,*"), Margin = new Thickness(16) };
            for (int i = 0; i < rows.Length; i++)
            {
                g.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var l = new TextBlock
                {
                    Text = rows[i].label, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 6, 12, 6),
                };
                Grid.SetRow(l, i);
                g.Children.Add(l);
                var c = rows[i].c;
                c.Margin = new Thickness(0, 4);
                c.HorizontalAlignment = HorizontalAlignment.Left;
                Grid.SetRow(c, i); Grid.SetColumn(c, 1);
                g.Children.Add(c);
            }
            return new ScrollViewer { Content = g };
        }

        private static TabItem Tab(string header, Control content) => new()
        {
            Header = new TextBlock { Text = header, FontSize = 15 },
            Content = content is ScrollViewer ? content : new ScrollViewer { Content = new Border { Padding = new Thickness(16), Child = content } },
        };
    }
}
