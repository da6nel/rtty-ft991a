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
using Rtty.Logging;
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
        private readonly ComboBox _cPreset, _cRcvd;
        private readonly TextBox _cId, _cTitle, _cNr, _cZone, _cText;
        private readonly CheckBox _cExNr, _cExZone, _cExTime;
        private readonly TextBox _logFile, _exportDir, _qrzKey, _hrdCall, _hrdCode;
        private readonly CheckBox _qrzOn, _hrdOn, _cqAnswer, _cqBanks, _clOn;
        private readonly TextBox _clHost, _clPort;
        private readonly NumericUpDown _cqPause, _cqMax, _cqMin;
        private readonly ComboBox _freqLook, _meterLook;
        private readonly CheckBox _qrzLookup;
        private readonly ComboBox _clPreset;
        /// <summary>Seite „Anzeige“ gewählt (true) oder verlassen.</summary>
        public event Action<bool>? DisplayPage;
        /// <summary>Andere Frequenzanzeige oder anderes S-Meter gewählt, noch nicht gespeichert.</summary>
        public event Action<int, int>? LookChanged;
        private readonly TextBox _qrzUser, _qrzPass;
        private static TextBox Theme_Input(string t) => Ui.Input(t, "", 14);

        public SettingsWindow(AppSettings s, string? tab = null)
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

            // ---- Makros (drei Ebenen)
            var mac = new StackPanel { Spacing = 6 };
            mac.Children.Add(Hint("Platzhalter: {MYCALL} {CALL} {NAME} {MYNAME} {LOC} {RST} {EXCH} {NR}. Zeilenumbruch mit \\n. Schneller: Stift in der Makrotaste oder Rechtsklick."));
            // CQ-Automatik (F1 wiederholen), wie CWKey 0.9.9
            NumericUpDown N(int v, int min, int max) => new() { Value = v, Minimum = min, Maximum = max, Increment = 1, FormatString = "0", Width = 120, FontFamily = Ui.Mono };
            _cqPause = N(s.CqPauseS, 2, 60); _cqMax = N(s.CqMaxCalls, 1, 99); _cqMin = N(s.CqMaxMin, 1, 60);
            _cqAnswer = Check("Stoppen, sobald jemand antwortet", s.CqStopOnAnswer);
            _cqBanks = Check("Auch F1 der Ebene 2 (Ragchew) – Ebene 1 und Contest immer", s.CqAllBanks);
            mac.Children.Add(new TextBlock { Text = "CQ-Automatik (↻ in F1, Umschalt + F1)", FontWeight = FontWeight.Bold, Foreground = Ui.B(Ui.Accent), Margin = new Thickness(0, 10, 0, 2) });
            StackPanel Row(string label, Control c) => new() { Orientation = Orientation.Horizontal, Spacing = 10, Children = { new TextBlock { Text = label, Width = 220, Foreground = Ui.B(Ui.Dim), VerticalAlignment = VerticalAlignment.Center }, c } };
            mac.Children.Add(Row("Pause zwischen den Rufen (s)", _cqPause));
            mac.Children.Add(Row("Höchstens Rufe", _cqMax));
            mac.Children.Add(Row("Höchstens Minuten", _cqMin));
            mac.Children.Add(_cqAnswer); mac.Children.Add(_cqBanks);
            string[] banks = { "Ebene 1 · Standard", "Ebene 2 · Ragchew", "Ebene 3 · Contest" };
            for (int i = 0; i < AppSettings.MacroCount; i++)
            {
                if (i % 8 == 0) mac.Children.Add(new TextBlock { Text = banks[i / 8], FontWeight = FontWeight.Bold, Foreground = Ui.B(Ui.Accent), Margin = new Thickness(0, 10, 0, 2) });
                var m = i < s.Macros.Count ? s.Macros[i] : new Macro();
                var l = Ui.Input(m.Label, $"F{i % 8 + 1}", 14); l.Width = 130;
                var t = Ui.Input(m.Text.Replace("\n", "\\n"), "Text", 14); t.MinWidth = 470;
                _macros.Add((l, t));
                mac.Children.Add(new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 8,
                    Children = { Ui.MonoText($"F{i % 8 + 1}", 14, true, Ui.Dim), l, t },
                });
            }

            // ---- Contest
            _cPreset = Combo(ContestPreset.All.Select(p => p.Title).ToArray(), ContestPreset.Find(s.ContestPreset).Title);
            _cId = Theme_Input(s.ContestId); _cTitle = Theme_Input(s.ContestTitle);
            _cNr = Theme_Input(s.ContestNr.ToString()); _cZone = Theme_Input(s.CqZone); _cText = Theme_Input(s.ExchText);
            _cExNr = Check("Laufende Nummer senden", s.ExchNr);
            _cExZone = Check("CQ-Zone senden", s.ExchZone);
            _cExTime = Check("Uhrzeit (UTC) senden – BARTG", s.ExchTime);
            _cRcvd = Combo(new[] { "1", "2", "3" }, Math.Clamp(s.ContestRcvdFields, 1, 3).ToString());
            var presetHint = Hint(ContestPreset.Find(s.ContestPreset).Hint);
            _cPreset.SelectionChanged += (_, _) =>
            {
                var p = ContestPreset.All[Math.Max(0, _cPreset.SelectedIndex)];
                if (p.CabrilloId.Length > 0) _cId.Text = p.CabrilloId;
                _cTitle.Text = p.Title;
                _cExNr.IsChecked = p.Nr; _cExZone.IsChecked = p.Zone; _cExTime.IsChecked = p.Time;
                _cRcvd.SelectedItem = p.RcvdFields.ToString();
                presetHint.Text = p.Hint;
            };
            var contest = Form(
                ("Contest", _cPreset), ("", presetHint), ("Cabrillo-Kennung", _cId), ("Titel", _cTitle), ("Nächste Nummer", _cNr),
                ("", _cExNr), ("", _cExZone), ("CQ-Zone", _cZone), ("", _cExTime), ("Zusätzlich senden", _cText), ("Teile erhalten", _cRcvd),
                ("", Hint("Ein neuer Contest (neue Datei, Nummer 001) beginnt im Contest-Logbuch mit „Neuer Contest“. Contest-Betrieb: Makro-Ebene 3 (Strg + 3).")));

            // ---- Anzeige: Frequenzanzeige und S-Meter wie in CWKey 0.9.12, sofort zu sehen; „Abbrechen“ stellt zurück
            _freqLook = new ComboBox { ItemsSource = new[] { "Nacht-Glas", "Bernstein-LCD", "Bernstein-VFD (glühend)", "Hell-LCD" }, MinWidth = 300, SelectedIndex = Math.Clamp(s.FreqLook, 0, 3) };
            _meterLook = new ComboBox { ItemsSource = new[] { "Kein S-Meter (wie bisher)", "Zeiger (hinterleuchtetes Instrument)", "LCD (Segmente)", "Nacht-Glas (Zeiger)", "Flachinstrument (waagerechte Skala)" }, MinWidth = 300, SelectedIndex = Math.Clamp(s.MeterLook, 0, 4) };
            // bewegtes Beispiel: bei schmalem Fenster ist das S-Meter im Hauptfenster evtl. ausgeblendet
            var demoMeter = new Controls.SMeter();
            var demoNone = Hint("Kein S-Meter neben der Frequenz.");
            void ShowDemo()
            {
                int f = Math.Max(0, _freqLook.SelectedIndex), m = Math.Max(0, _meterLook.SelectedIndex);
                demoMeter.Look = MainWindow.MeterOf(m);
                MainWindow.ColorMeter(demoMeter, (Controls.FreqLook)f);
                demoMeter.IsVisible = m > 0; demoNone.IsVisible = m == 0;
            }
            ShowDemo();
            void LookPicked() { ShowDemo(); LookChanged?.Invoke(Math.Max(0, _freqLook.SelectedIndex), Math.Max(0, _meterLook.SelectedIndex)); }
            _freqLook.SelectionChanged += (_, _) => LookPicked();
            _meterLook.SelectionChanged += (_, _) => LookPicked();
            var began = DateTime.UtcNow;
            var demo = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            demo.Tick += (_, _) => demoMeter.Set(-80 + 28 * Math.Sin((DateTime.UtcNow - began).TotalSeconds * 1.3));
            Opened += (_, _) => demo.Start();
            Closed += (_, _) => demo.Stop();
            var display = Form(
                ("Frequenzanzeige", _freqLook),
                ("", Hint("Funkgeräte-Display mit Anzeigefeldern für CAT, RX, TX, Betriebsart und Band; ohne Verbindung OFFLINE, beim Senden ON AIR mit Leistung, SWR und Sendezeit. Klick auf eine Ziffer setzt den Abstimmschritt (Strich darunter), Mausrad neben den Ziffern stimmt in diesem Schritt ab, Mausrad über einer Ziffer in genau dieser Stelle. Rechtsklick auf eine Ziffer rundet ab dort (3.591.270 → 3.591.000).")),
                ("S-Meter", _meterLook), ("Beispiel", new Panel { Height = 104, Children = { demoMeter, demoNone } }),
                ("", Hint("Beides ist sofort im Hauptfenster zu sehen. „Speichern“ behält es, „Abbrechen“ stellt den alten Stand wieder her. Das Flachinstrument nimmt die Farben der Frequenzanzeige.")),
                ("", Hint("Neben der Frequenz. In schmaleren Fenstern wird es kleiner, unter etwa 1430 px Breite blendet es sich aus, damit oben rechts alles erreichbar bleibt. Empfang: S-Stufe und ≈ dBm vom FT-991A (SM0). Senden: Leistung, SWR und ALC (RM5, RM6, RM4). Ohne CAT (nur Audio) bleibt der Zeiger in Ruhe.")));

            // ---- Logbuch
            _logFile = Ui.Input(s.LogFile, MainLog.DefaultPath, 13); _logFile.Width = 380;
            _exportDir = Ui.Input(s.AdifExportFolder, "leer = jedes Mal frei wählen", 13); _exportDir.Width = 380;
            var logPick = Ui.Btn("Datei …");
            logPick.Click += async (_, _) =>
            {
                var f = await StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
                {
                    Title = "Logbuch-Datei (ADIF)", SuggestedFileName = System.IO.Path.GetFileName(MainLog.FilePath), DefaultExtension = "adi",
                    ShowOverwritePrompt = false,
                    FileTypeChoices = new[] { new Avalonia.Platform.Storage.FilePickerFileType("ADIF") { Patterns = new[] { "*.adi", "*.adif" } } },
                });
                if (f != null) _logFile.Text = f.Path.LocalPath;
            };
            var dirPick = Ui.Btn("Ordner …");
            dirPick.Click += async (_, _) =>
            {
                var d = await StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions { Title = "Export-Ordner", AllowMultiple = false });
                if (d.Count > 0) _exportDir.Text = d[0].Path.LocalPath;
            };
            _qrzOn = Check("QSOs zu QRZ.com hochladen", s.QrzOn);
            _qrzKey = Ui.Input(s.QrzApiKey, "API-Schlüssel des QRZ-Logbuchs", 13); _qrzKey.Width = 380; _qrzKey.PasswordChar = '•';
            _qrzLookup = Check("Gegenstation bei QRZ.com nachschlagen (Name, QTH, Locator im QSO-Assistenten)", s.QrzLookupOn);
            _qrzUser = Ui.Input(s.QrzUser, "leer = eigenes Rufzeichen", 13); _qrzUser.Width = 240;
            _qrzPass = Ui.Input(s.QrzPassword, "Passwort von QRZ.com", 13); _qrzPass.Width = 240; _qrzPass.PasswordChar = '•';
            var qrzCheck = Ui.Btn("Prüfen");
            var qrzCheckMsg = Hint("");
            qrzCheck.Click += async (_, _) =>
            {
                string u = (_qrzUser.Text ?? "").Trim(); if (u.Length == 0) u = (_myCall.Text ?? "").Trim();
                qrzCheckMsg.Text = "prüfe …"; qrzCheckMsg.Foreground = Ui.B(Ui.Faint);
                var (ok, msg) = await QrzXml.CheckLoginAsync(u, _qrzPass.Text ?? "");
                qrzCheckMsg.Text = (ok ? "✓ " : "✗ ") + msg; qrzCheckMsg.Foreground = Ui.B(ok ? Ui.Ok : Ui.Bad);
            };
            _hrdOn = Check("QSOs zu HRDLog.net hochladen", s.HrdLogOn);
            _hrdCall = Ui.Input(s.HrdLogCall, "leer = eigenes Rufzeichen", 13); _hrdCall.Width = 380;
            _hrdCode = Ui.Input(s.HrdLogCode, "Upload-Code von HRDLog.net", 13); _hrdCode.Width = 380; _hrdCode.PasswordChar = '•';
            StackPanel Line(Control a, Control b) => new() { Orientation = Orientation.Horizontal, Spacing = 8, Children = { a, b } };
            _clOn = Check("DX-Cluster-Spots im Wasserfall zeigen", s.ClusterOn);
            _clHost = Ui.Input(s.ClusterHost, "Adresse", 13); _clHost.Width = 240;
            _clPort = Ui.Input(s.ClusterPort.ToString(CultureInfo.InvariantCulture), "Port", 13); _clPort.Width = 100;
            var presets = Rtty.Spots.ClusterPreset.All;
            _clPreset = new ComboBox { ItemsSource = presets.Select(p => p.Title).Append("Eigene Adresse").ToArray(), MinWidth = 300 };
            int PresetNow() { int i = Array.IndexOf(presets, Rtty.Spots.ClusterPreset.Find(_clHost.Text ?? "", int.TryParse(_clPort.Text, out int cp0) ? cp0 : 0)); return i < 0 ? presets.Length : i; }
            _clPreset.SelectedIndex = PresetNow();
            _clPreset.SelectionChanged += (_, _) =>
            {
                int i = _clPreset.SelectedIndex;
                if (i >= 0 && i < presets.Length && i != PresetNow()) { _clHost.Text = presets[i].Host; _clPort.Text = presets[i].Port.ToString(CultureInfo.InvariantCulture); }
            };
            _clHost.LostFocus += (_, _) => _clPreset.SelectedIndex = PresetNow();
            _clPort.LostFocus += (_, _) => _clPreset.SelectedIndex = PresetNow();
            var logbook = Form(
                ("Logbuch-Datei", Line(_logFile, logPick)),
                ("", Hint("Leer lassen für die Standard-Datei. Eine vorhandene ADIF-Datei (z. B. aus CWKey) kann hier gewählt werden; neue QSOs werden angehängt.")),
                ("Export-Pfad", Line(_exportDir, dirPick)),
                ("", Hint("Mit Export-Pfad speichert „Exportieren“ im Logbuch-Fenster direkt dort (Dateiname Rufzeichen_Datum). „Speichern unter …“ wählt Ort und Name immer frei.")),
                ("", _qrzLookup), ("QRZ-Benutzername", _qrzUser), ("QRZ-Passwort", Line(_qrzPass, qrzCheck)), ("", qrzCheckMsg),
                ("", Hint("Wie in CWKey: Name, QTH und Locator gibt es nur mit einem QRZ-Abo ab Stufe „XML“. Ohne Abo zeigt der Assistent Land, Präfix und die Entfernung zur Landesmitte.")),
                ("", _qrzOn), ("QRZ API-Schlüssel", _qrzKey),
                ("", _hrdOn), ("HRDLog Rufzeichen", _hrdCall), ("HRDLog Upload-Code", _hrdCode),
                ("", _clOn), ("DX-Cluster", _clPreset), ("Cluster-Adresse", _clHost), ("Cluster-Port", _clPort),
                ("", Hint("Die öffentlichen Cluster laufen ohne Log4OM. Angemeldet wird mit deinem Rufzeichen, Spots werden nur empfangen. Dort fordert das Programm zusätzlich die Meldungen der RTTY-Skimmer an.")));

            var tabs = new TabControl
            {
                Items =
                {
                    Tab("Station", station), Tab("Funkgerät", rig), Tab("Audio", audio),
                    Tab("RTTY", rtty), Tab("Makros", mac), Tab("Contest", contest), Tab("Logbuch", logbook), Tab("Anzeige", display),
                },
            };

            tabs.SelectionChanged += (_, e) => { if (ReferenceEquals(e.Source, tabs)) DisplayPage?.Invoke((tabs.SelectedItem as TabItem)?.Header is TextBlock { Text: "Anzeige" }); };
            if (tab != null)
                foreach (var it in tabs.Items.OfType<TabItem>())
                    if (it.Header is TextBlock h && h.Text == tab) { tabs.SelectedItem = it; break; }

            var ok = Ui.Btn("Speichern", primary: true);
            var cancel = Ui.Btn("Abbrechen");
            ok.Click += (_, _) => { try { Close(Collect()); } catch (Exception ex) { Title = "Fehler: " + ex.Message; } };
            cancel.Click += (_, _) => Close(null);
            var exp = Ui.Btn("Sichern …");
            var imp = Ui.Btn("Laden …");
            ToolTip.SetTip(exp, "Alle Einstellungen (inkl. Makros, Contest, Cluster) in eine Datei sichern");
            ToolTip.SetTip(imp, "Einstellungen aus einer Sicherungsdatei laden und sofort übernehmen");
            var fileType = new Avalonia.Platform.Storage.FilePickerFileType("Einstellungen (JSON)") { Patterns = new[] { "*.json" } };
            exp.Click += async (_, _) =>
            {
                try
                {
                    var data = Collect().ToJson();
                    var f = await StorageProvider.SaveFilePickerAsync(new Avalonia.Platform.Storage.FilePickerSaveOptions
                    {
                        Title = "Einstellungen sichern",
                        SuggestedFileName = $"RTTY-FT991A-Einstellungen_{DateTime.Now:yyyy-MM-dd}.json",
                        DefaultExtension = "json",
                        FileTypeChoices = new[] { fileType },
                    });
                    if (f == null) return;
                    await using var st = await f.OpenWriteAsync();
                    if (st.CanSeek) st.SetLength(0);
                    await st.WriteAsync(System.Text.Encoding.UTF8.GetBytes(data));
                    Title = "Einstellungen gesichert: " + f.Name;
                }
                catch (Exception ex) { Title = "Fehler: " + ex.Message; }
            };
            imp.Click += async (_, _) =>
            {
                try
                {
                    var fs = await StorageProvider.OpenFilePickerAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                    {
                        Title = "Einstellungen laden", AllowMultiple = false, FileTypeFilter = new[] { fileType },
                    });
                    if (fs.Count == 0) return;
                    await using var st = await fs[0].OpenReadAsync();
                    using var rd = new System.IO.StreamReader(st);
                    Close(AppSettings.FromJson(await rd.ReadToEndAsync()));
                }
                catch (Exception ex) { Title = "Fehler beim Laden: " + ex.Message; }
            };
            var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { exp, imp } };
            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { cancel, ok } };
            var buttons = new DockPanel { Margin = new Thickness(16) };
            DockPanel.SetDock(left, Dock.Left);
            right.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Children.Add(left);
            buttons.Children.Add(right);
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
            s.FreqLook = Math.Max(0, _freqLook.SelectedIndex);
            s.QrzLookupOn = _qrzLookup.IsChecked == true;
            s.QrzUser = (_qrzUser.Text ?? "").Trim();
            s.QrzPassword = _qrzPass.Text ?? "";
            s.MeterLook = Math.Max(0, _meterLook.SelectedIndex);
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
            var cp = ContestPreset.All[Math.Max(0, _cPreset.SelectedIndex)];
            if (cp.Key != s.ContestPreset) { s.ContestPreset = cp.Key; }
            string newId = (_cId.Text ?? "").Trim().ToUpperInvariant();
            if (newId != s.ContestId) { s.ContestId = newId; s.ContestFile = ""; }
            s.ContestTitle = (_cTitle.Text ?? "").Trim();
            if (int.TryParse(_cNr.Text, out int nr) && nr >= 1) s.ContestNr = nr;
            s.CqZone = (_cZone.Text ?? "14").Trim();
            s.ExchText = (_cText.Text ?? "").Trim().ToUpperInvariant();
            s.ExchNr = _cExNr.IsChecked == true; s.ExchZone = _cExZone.IsChecked == true; s.ExchTime = _cExTime.IsChecked == true;
            s.ContestRcvdFields = int.TryParse(_cRcvd.SelectedItem as string, out int rf) ? rf : 1;
            s.CqPauseS = (int)(_cqPause.Value ?? 5); s.CqMaxCalls = (int)(_cqMax.Value ?? 10); s.CqMaxMin = (int)(_cqMin.Value ?? 10);
            s.CqStopOnAnswer = _cqAnswer.IsChecked == true; s.CqAllBanks = _cqBanks.IsChecked == true;
            s.ClusterOn = _clOn.IsChecked == true;
            // selbst gewählt: die einmalige Umstellung von Log4OM auf den öffentlichen Cluster entfällt
            if ((_clHost.Text ?? "").Trim() != s.ClusterHost) s.ClusterLocalChecked = true;
            s.ClusterHost = (_clHost.Text ?? "").Trim();
            if (int.TryParse(_clPort.Text, out int clp) && clp > 0 && clp < 65536) s.ClusterPort = clp;
            s.LogFile = (_logFile.Text ?? "").Trim();
            s.AdifExportFolder = (_exportDir.Text ?? "").Trim();
            s.QrzOn = _qrzOn.IsChecked == true; s.QrzApiKey = (_qrzKey.Text ?? "").Trim();
            s.HrdLogOn = _hrdOn.IsChecked == true; s.HrdLogCall = (_hrdCall.Text ?? "").Trim().ToUpperInvariant(); s.HrdLogCode = (_hrdCode.Text ?? "").Trim();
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
