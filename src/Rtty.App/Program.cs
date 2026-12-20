// RTTY · FT-991A Edition · DA6NEL
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Rtty.App
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += (_, e) => LogToFile("FEHLER: " + e.ExceptionObject);
            try { BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
            catch (Exception ex) { LogToFile("FEHLER beim Start: " + ex); throw; }
        }

        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();

        /// <summary>Protokoll für die Fehlersuche: %APPDATA%\RTTY-FT991A\rtty-log.txt.</summary>
        public static void LogToFile(string line)
        {
            try
            {
                string f = Path.Combine(Settings.AppSettings.Folder, "rtty-log.txt");
                if (File.Exists(f) && new FileInfo(f).Length > 2_000_000) File.Delete(f);
                File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
            }
            catch { }
        }
    }

    public sealed class App : Application
    {
        public override void Initialize()
        {
            Styles.Add(new FluentTheme());
            Ui.AddStyles(Styles);
            Ui.AddResources(Resources);
            RequestedThemeVariant = ThemeVariant.Dark;
        }

        public override void OnFrameworkInitializationCompleted()
        {
            // Fehler im Oberflächen-Thread protokollieren statt das Programm zu schließen
            Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                Program.LogToFile("FEHLER (Oberfläche): " + e.Exception);
                e.Handled = true;
            };
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
            {
                var st = Settings.AppSettings.Load();
                Program.LogToFile(Settings.AppSettings.LoadInfo);
                d.MainWindow = new MainWindow(st);
            }
            base.OnFrameworkInitializationCompleted();
        }
    }
}
