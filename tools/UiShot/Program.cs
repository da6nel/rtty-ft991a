// RTTY · FT-991A Edition · DA6NEL — Bildschirmfotos ohne Funkgerät und Bildschirm:
//   dotnet run -c Release --project tools/UiShot -- <Zielordner>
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

    static void Save(Window w, string dir, string name) { Pump(150); w.CaptureRenderedFrame()!.Save(Path.Combine(dir, name + ".png")); }

    static (MainWindow w, FakeRig rig) Open(AppSettings s, double width, double height)
    {
        var w = new MainWindow(s) { Width = width, Height = height };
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

    static int Main(string[] args)
    {
        string dir = Path.GetFullPath(args.Length > 0 ? args[0] : "shots");
        Directory.CreateDirectory(dir);
        string home = Path.Combine(Path.GetTempPath(), "uishot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(home);
        Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", home);
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).WithInterFont().SetupWithoutStarting();

        AppSettings S() => new() { MyCall = "DA6NEL", MyLocator = "JO60PU", ClusterOn = false, AwardRbn = false, DxAlertRbn = false, MeterLook = 4, Link = CatLink.None };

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
        Check(w.WindowState == WindowState.FullScreen && ((Control)Get(w, "_minBtn")!).IsVisible, "F11 schaltet Vollbild ein");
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
        Call(w, "OpenLogbook"); Pump(300);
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

        // ohne Rufzeichen: kein Cluster, kein Senden
        var s4 = S(); s4.MyCall = ""; s4.ClusterOn = true;
        (w, _) = Open(s4, 1400, 880);
        Check(Get(w, "_cluster") == null && !(bool)Call(w, "TxAllowed")!, "ohne Rufzeichen: kein Cluster, kein Senden");
        w.Close();
        Check(!File.ReadAllText(Path.Combine(AppSettings.Folder, "rtty-log.txt")).Contains("FEHLER"), "kein Fehler im Protokoll");
        try { Directory.Delete(home, true); } catch { }
        return _bad == 0 ? 0 : 1;
    }
}
