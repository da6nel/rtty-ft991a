// RTTY · FT-991A Edition · DA6NEL — Bildschirmfotos ohne Funkgerät und Bildschirm:
//   dotnet run -c Release --project tools/UiShot -- <Zielordner> [assistent|readme]
// „readme“ macht die Bilder für docs/bilder (doppelte Auflösung), mit RTTY_WAV=<Mitschnitt aus testdata> auch mit echtem Signal.
// Läuft mit eigenem Einstellungsordner (XDG_CONFIG_HOME wird umgebogen) und ohne Netz.
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Rtty.App;
using Rtty.Rig;
using Rtty.Settings;
using Rtty.Spots;

sealed class FakeRig : RigBase
{
    public override string LinkName => "CAT";
    public override string Endpoint => "COM5";
    public FakeRig() { Connected = Ready = true; Device = "FT-991A"; Status = "FT-991A bereit"; FreqA = 14_085_000; ModeCode = '8'; RxDbm = -63; FilterHz = 500; PowerW = 50; }
    public void Tx(bool on) { Trx = on; TxPowerW = on ? 50 : double.NaN; TxSwr = on ? 1.3 : double.NaN; TxAlc = on ? 0.1 : double.NaN; Changed(); }
    public override void Start() { }
    public void Level(float dbm) { RxDbm = dbm; Changed(); }
    public override Task<bool> SetFreqAsync(long hz) { FreqA = hz; Changed(); return Task.FromResult(true); }
    public override Task<bool> SetDataLsbAsync() => Task.FromResult(true);
    public override Task<bool> SetPttAsync(bool tx) => Task.FromResult(false);
}

static class Shot
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static object? Get(object o, string f) => o.GetType().GetField(f, Any)!.GetValue(o);
    static void Set(object o, string f, object? v) => o.GetType().GetField(f, Any)!.SetValue(o, v);
    static object? Call(object o, string m, params object?[] a) => o.GetType().GetMethod(m, Any)!.Invoke(o, a);
    static int _bad;
    static void Check(bool ok, string what) { Console.WriteLine((ok ? "ok      " : "FEHLER  ") + what); if (!ok) _bad++; }

    static void Pump(int ms = 400)
    {
        var end = DateTime.UtcNow.AddMilliseconds(ms);
        while (DateTime.UtcNow < end) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Thread.Sleep(10); }
    }

    static bool _big;

    /// <summary>Doppelte Auflösung für die Bilder in docs/bilder (vor Show aufrufen).</summary>
    static void Big(Window w)
    {
        if (!_big) return;
        var impl = w.PlatformImpl!;
        for (var t = impl.GetType(); t != null; t = t.BaseType) t.GetField("<RenderScaling>k__BackingField", Any)?.SetValue(impl, 2.0);
        (typeof(TopLevel).Assembly.GetType("Avalonia.Platform.ITopLevelImpl")!.GetProperty("ScalingChanged", Any)!.GetValue(impl) as Action<double>)?.Invoke(2);
    }

    static void Save(Window w, string dir, string name)
    {
        Pump(150);
        w.CaptureRenderedFrame()!.Save(Path.Combine(dir, name + ".png")); }

    static (MainWindow w, FakeRig rig) Open(AppSettings s, double width, double height)
    {
        if (_big) s.MyLocator = "JO60";
        var w = new MainWindow(s) { Width = width, Height = height };
        Big(w);
        Set(w, "_updateNext", DateTime.MaxValue);   // keine Anfrage bei GitHub
        w.Show();
        Pump(200);
        var st = Get(w, "_st")!;
        var rig = new FakeRig();
        st.GetType().GetProperty("Rig")!.SetValue(st, rig);
        Call(w, "UpdateRig");
        Pump(1500);
        return (w, rig);
    }

    /// <summary>QSO-Assistent im Ablauf: aus dem Log, aus dem Text, Vorschlag, 73, Loggen, nächste Station, Contest.</summary>
    static void Assist(AppSettings s, string dir, string home)
    {
        s.QrzLookupOn = false; s.LogFile = Path.Combine(home, "log.adi"); s.AwardOn = false; s.ContestFile = Path.Combine(home, "contest.adi"); s.MyName = "DANIEL";
        Rtty.Logging.MainLog.Custom = s.LogFile;
        void L(long hz, int m, int d, string q, string g) { var t = new DateTime(2026, m, d, 18, 42, 0, DateTimeKind.Utc); Rtty.Logging.MainLog.Add(new Rtty.Logging.Qso { Call = "DL1ABC", FrequencyHz = hz, StartUtc = t, EndUtc = t, Name = "PETER", Qth = q, Grid = g }); }
        L(3_585_000, 9, 3, "", ""); L(3_585_000, 10, 9, "DRESDEN", "JO61UB"); L(7_045_000, 11, 14, "DRESDEN", "");
        var (w, rig) = Open(s, 1490, 830);
        var a = (QsoAssist.QsoAssistant)Get(w, "_assist")!; var call = (TextBox)Get(w, "_call")!; var log = (Button)Get(w, "_logBtn")!; var view = Get(w, "_text")!;
        void Hear(string t) { Call(view, "AddShown", t.Select(c => new Rtty.Decoding.ShownChar { C = c, Original = c }).ToList()); Call(w, "AutoFill", t); Pump(150); }
        void Ticks() { ((System.Collections.IList)Get(w, "_signal")!).Clear(); for (int i = 0; i < 9; i++) Call(w, "AssistTick", 20.0); Pump(100); }
        void Click(Button b) { b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Pump(200); }
        string F() => $"{a.RstSent.Text}/{a.RstRcvd.Text} {a.OpName.Text}|{a.OpQth.Text}|{a.OpGrid.Text}";
        string Send(string t) => (string)Call(w, "Expand", t)!;

        call.Text = "DL1ABC"; Pump(300);
        Check(F() == "599/599 PETER|DRESDEN|JO61UB", "Assistent: Name, QTH und Locator aus dem Log: " + F());
        Save(w, dir, "assistent-1-log");
        Call(w, "OpenLogbook", "DL1ABC"); Pump(300); Check(((TextBox)Get(Get(w, "_logbook")!, "_search")!).Text == "DL1ABC", "Logbuch zeigt nur diese Station"); ((Window)Get(w, "_logbook")!).Close(); Pump(100);

        Hear("\r\nDA6NEL DE OE1XYZ OE1XYZ K\r\n"); Call(w, "SetCall", "OE1XYZ"); Pump(300);
        Check(F() == "599/599 ||", "neue Station: Felder leer: " + F());
        Hear("DA6NEL DE OE1XYZ TNX FER CALL\r\nUR RST TOO 599\r\nNAME CHRIS CHRIS CHRIS\r\nQTH BAD ISCHL\r\nLOC JN67TR\r\nHW?\r\n");
        Check(F() == "599/599 CHRIS|BAD ISCHL|JN67TR", "aus dem Text: " + F());
        rig.Level(-85); Ticks(); var sug = (Button)Get(a, "_suggest")!;
        Check(sug.IsVisible && a.RstSent.Text == "599", "Vorschlag steht nur als Knopf da");
        Save(w, dir, "assistent-2-qso");
        Click(sug); Check(a.RstSent.Text == "579" && Send("UR {RST} {NAME}") == "UR 579 CHRIS", "Klick übernimmt 579, Makro sendet 579");
        Call(w, "SetBank", 1); Pump(300); Check(F().StartsWith("579/599 CHRIS|BAD"), "Makro-Ebene gewechselt: alles bleibt"); Call(w, "SetBank", 0); Pump(200);
        Hear("73 73\r\n"); Ticks(); Check(log.Effect == null, "73 vor der eigenen Sendung: keine Erinnerung");
        Call(w, "AssistTxStarts"); Call(w, "AssistSent", "OE1XYZ DE DA6NEL UR 579 579 BK"); Ticks(); Check(log.Effect == null, "mitten im QSO: keine Erinnerung");
        Hear("\r\nR R TNX FER QSO DANIEL\r\n73 73 DA6NEL DE OE1XYZ SK\r\n"); Ticks();
        Check(log.Effect != null, "nach 73 leuchtet LOG QSO"); Save(w, dir, "assistent-3-73");
        Call(w, "LogQso"); Pump(300); Ticks();
        var e = Rtty.Logging.MainLog.Entries()[^1];
        Check(e.Call == "OE1XYZ" && e.RstSent == "579" && e.Name == "CHRIS" && e.Qth == "BAD ISCHL" && e.Locator == "JN67TR", $"geloggt: {e.Call} {e.RstSent} {e.Name} {e.Qth} {e.Locator}");
        Check(log.Effect == null && F() == "599/599 ||", "nach dem Loggen: leer, Rapport wieder 599: " + F());

        call.Text = "PA7RA"; Pump(200); a.OpName.Text = "RIEN"; Pump(100); Hear("DE PA7RA NAME PIET PIET\r\n");
        Check(a.OpName.Text == "RIEN", "von Hand Geschriebenes bleibt");
        Call(w, "SetCall", "DL1ABC"); Pump(200); Check(F() == "599/599 PETER|DRESDEN|JO61UB", "nächste Station per Klick: " + F());

        call.Text = ""; Pump(100); Call(w, "SetBank", 2); Pump(200); Call(w, "SetCall", "OK2PVF"); Pump(200); Hear("DA6NEL 599 042 042 "); Ticks();
        Check(!a.IsVisible && ((TextBox)Get(w, "_exch")!).Text == "042" && Send("{RST}") == "599", "Contest: eigene Kachel mit Austausch wie bisher");
        Save(w, dir, "assistent-4-contest");
        Call(w, "ContestLogNext"); Pump(200); Check(Rtty.Logging.MainLog.Entries()[^1].Call == "OK2PVF" && ((TextBox)Get(w, "_exch")!).Text == "", "Contest: F9 loggt und leert");
        w.Close(); Pump(100); Rtty.Logging.MainLog.Custom = "";
    }

    /// <summary>Bilder für README und docs/bilder.</summary>
    static void Readme(AppSettings s, string dir, string home)
    {
        _big = true;
        s.QrzLookupOn = false; s.LogFile = Path.Combine(home, "leer.adi"); s.ContestFile = Path.Combine(home, "leer-contest.adi"); s.AwardOn = true; s.MeterLook = 1;
        Rtty.Logging.MainLog.Custom = s.LogFile;
        var (w, rig) = Open(s, 1600, 900);
        _ = rig.SetFreqAsync(3_591_500); rig.Level(-73); Call(w, "UpdateRig");
        ((RttySpots)Get(w, "_awardSpots")!).Add(new ClusterSpot(3_586_100, "DA0WWA", "DL8LAS", "RTTY 17 dB", DateTime.UtcNow), "Cluster"); Call(w, "AwardTick");
        Pump(22000); Call(w, "SetCall", "DK3NU"); Pump(3000); for (int i = 0; i < 10; i++) Call(w, "Tick"); Save(w, dir, "hauptfenster");
        Call(w, "SetBank", 2); Pump(14000); Call(w, "SetCall", "S53P"); Pump(500); Save(w, dir, "contest");
        _ = (Task)Call(w, "OpenSettings", new object?[] { null })!; Pump(300);
        var set = (SettingsWindow)w.OwnedWindows.First(x => x is SettingsWindow);
        ((TabControl)set.GetVisualDescendants().First(x => x is TabControl)).SelectedIndex = 7; ((ComboBox)Get(set, "_meterLook")!).SelectedIndex = 4; Pump(600); Save(set, dir, "anzeige"); set.Close(); Pump(200);
        w.Close(); Pump(100);
        var info = new InfoWindow(); Big(info); info.Show(); Save(info, dir, "info"); info.Close();
    }

    static int Main(string[] args)
    {
        string dir = Path.GetFullPath(args.Length > 0 ? args[0] : "shots");
        Directory.CreateDirectory(dir);
        string home = Path.Combine(Path.GetTempPath(), "uishot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(home);
        Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", home);
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).WithInterFont().SetupWithoutStarting();

        AppSettings S() => new() { MyCall = "DA6NEL", MyLocator = "JO60PU", ClusterOn = false, AwardRbn = false, DxAlertRbn = false, MeterLook = 4, Link = CatLink.None };

        if (args.Length > 1 && args[1] == "assistent") { Assist(S(), dir, home); return _bad == 0 ? 0 : 1; }   // nur der QSO-Assistent

        if (args.Length > 1 && args[1] == "readme") { Readme(S(), dir, home); Environment.SetEnvironmentVariable("RTTY_WAV", null); Assist(S(), dir, home); return _bad == 0 ? 0 : 1; }

        // Fenster 1490 px breit (1920 px bei etwa 130 % Skalierung), Flachinstrument, DX-Alarm
        var s1 = S(); s1.DxAlertList = "3Y0K  Bouvet\nVP8*  Falkland";
        var (w, rig) = Open(s1, 1490, 830);
        var spots = (RttySpots)Get(w, "_awardSpots")!;
        spots.Add(new ClusterSpot(14_083_100, "3Y0K", "DL8LAS-#", "RTTY 17 dB", DateTime.UtcNow), "RBN");
        Call(w, "DxTick");
        Check(!((Border)Get(w, "_dxBar")!).IsVisible, "RBN-Meldung bleibt aus, wenn RBN abgewählt ist");
        spots.Add(new ClusterSpot(14_083_100, "3Y0K", "DL8LAS", "CW", DateTime.UtcNow), "Cluster");
        Call(w, "DxTick");
        Check(!((Border)Get(w, "_dxBar")!).IsVisible, "CW-Meldung löst keinen Alarm aus");
        spots.Add(new ClusterSpot(14_083_100, "VP8LP", "DL8LAS", "RTTY up 2", DateTime.UtcNow), "Cluster");
        Call(w, "DxTick");
        Check(((Border)Get(w, "_dxBar")!).IsVisible, "RTTY-Meldung zeigt die DX-Leiste (Platzhalter VP8*)");
        Check(((Control)Get(w, "_meterCard")!).IsVisible, "S-Meter bei 1490 px sichtbar");
        Save(w, dir, "fenster-1490");
        var meter = (Control)Get(w, "_meterCard")!; double mw = meter.Bounds.Width;

        rig.Tx(true); for (int i = 0; i < 25; i++) Call(w, "Tick"); Save(w, dir, "senden-1490"); rig.Tx(false); Pump(300);

        // Vollbild per F11
        w.KeyPress(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null); Pump(300);
        Check(w.WindowState == WindowState.FullScreen, "F11 schaltet Vollbild ein");
        w.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Pump(100);
        Check(w.WindowState == WindowState.FullScreen, "Esc beendet das Vollbild nicht");
        Check(Math.Abs(meter.Bounds.Width - mw) < 1, "S-Meter im Vollbild gleich breit");
        Save(w, dir, "vollbild-1490");
        Call(w, "StoreBounds"); Check(((AppSettings)Get(w, "_s")!).FullScreen, "Vollbild gemerkt");
        w.KeyPress(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null); Pump(200);
        Check(w.WindowState == WindowState.Normal, "F11 beendet das Vollbild");

        // Update-Leiste
        Set(w, "_updateInfo", new Rtty.Update.UpdateInfo(new Version(1, 4, 0), "v1.4.0", "https://x", "https://x", "RTTY-FT991A-Setup.exe"));
        Call(w, "ShowUpdateBar", true); Save(w, dir, "update-leiste"); Call(w, "ShowUpdateBar", false); Save(w, dir, "update-spaeter");

        // Logbuch: abgedunkelt
        Call(w, "OpenLogbook", new object?[] { null }); Pump(300);
        var dim = (Control)Get(w, "_dim")!;
        Check(dim.IsVisible, "Logbuch dunkelt das Hauptfenster ab"); Save(w, dir, "abgedunkelt-logbuch");
        ((Window)Get(w, "_logbook")!).Close(); Pump(200);
        Check(!dim.IsVisible, "Logbuch zu: wieder hell");

        // Einstellungen: abgedunkelt, Seite „Anzeige“ mit Sofort-Vorschau, Abbrechen stellt zurück
        foreach (bool save in new[] { false, true })
        {
            _ = (Task)Call(w, "OpenSettings", new object?[] { null })!; Pump(300);
            var set = (SettingsWindow)w.OwnedWindows.First(x => x is SettingsWindow);
            Check(dim.IsVisible, "Einstellungen dunkeln ab");
            var tabs = (TabControl)set.GetVisualDescendants().First(x => x is TabControl);
            tabs.SelectedIndex = 6; Pump(200); if (!save) { foreach (var sv in set.GetVisualDescendants().OfType<ScrollViewer>()) sv.ScrollToEnd(); Save(set, dir, "einstellungen-logbuch"); }
            tabs.SelectedIndex = 7; Pump(200);
            Check(!dim.IsVisible, "Seite Anzeige: Hauptfenster hell");
            ((ComboBox)Get(set, "_freqLook")!).SelectedIndex = 0; Pump(600);
            if (!save) { Save(set, dir, "einstellungen-anzeige"); Save(w, dir, "nachtglas-flach"); }
            Check((int)w.GetType().GetProperty("FreqLookNow", Any)!.GetValue(w)! == 0, "Auswahl sofort übernommen");
            string knopf = save ? "Speichern" : "Abbrechen";
            var b = set.GetVisualDescendants().OfType<Button>().First(x => x.Content as string == knopf);
            b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); Pump(300);
            Check(!dim.IsVisible, "Einstellungen zu: hell");
            Check((int)w.GetType().GetProperty("FreqLookNow", Any)!.GetValue(w)! == (save ? 0 : 1), knopf + (save ? " behält die Auswahl" : " stellt den alten Stand her"));
        }
        // DX-Fenster
        Call(w, "OpenDxWindow"); Pump(300); Save((Window)Get(w, "_dxWin")!, dir, "dx-fenster");
        w.Close(); Pump(100);
        Check(!File.ReadAllText(Path.Combine(AppSettings.Folder, "rtty-log.txt")).Contains("FEHLER"), "Protokoll sauber nach Fenster 1");
        var saved = AppSettings.FromJson(File.ReadAllText(AppSettings.FilePath));
        Check(saved.WinW == 1490 && saved.WinH == 830, $"Fenstergröße gespeichert ({saved.WinW}×{saved.WinH})");

        // großes Vollbild mit Text im Knopf, Zeigerinstrument
        var s2 = S(); s2.MeterLook = 1; s2.FullScreen = true;
        (w, rig) = Open(s2, 1920, 1080);
        Check(w.WindowState == WindowState.FullScreen, "startet wieder im Vollbild");
        Save(w, dir, "vollbild-1920"); w.Close();

        // Umstellung des Clusters: auf 127.0.0.1:7373 antwortet hier nichts
        var s3 = S(); s3.ClusterOn = true; s3.ClusterHost = "127.0.0.1"; s3.ClusterPort = 7373;
        (w, _) = Open(s3, 1400, 880); Pump(2500);
        var now = (AppSettings)Get(w, "_s")!;
        Check(now.ClusterHost == ClusterPreset.Default.Host && now.ClusterLocalChecked, "Cluster von Log4OM auf öffentlich umgestellt");
        w.Close();

        Assist(S(), dir, home);

        // ohne Rufzeichen: kein Cluster, kein Senden
        var s4 = S(); s4.MyCall = ""; s4.ClusterOn = true;
        (w, _) = Open(s4, 1400, 880);
        Check(Get(w, "_cluster") == null && !(bool)Call(w, "TxAllowed")!, "ohne Rufzeichen: kein Cluster, kein Senden");
        w.Close();
        var bad = File.ReadAllLines(Path.Combine(AppSettings.Folder, "rtty-log.txt")).Where(x => x.Contains("FEHLER")).ToList();
        Check(bad.Count == 0, "kein Fehler im Protokoll " + string.Join(" / ", bad));
        try { Directory.Delete(home, true); } catch { }
        return _bad == 0 ? 0 : 1;
    }
}
