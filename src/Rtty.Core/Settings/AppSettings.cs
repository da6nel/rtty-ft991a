// RTTY · FT-991A Edition · DA6NEL — Einstellungen (JSON im Benutzerordner)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rtty.Settings
{
    public enum CatLink
    {
        /// <summary>CAT direkt über die COM-Schnittstelle (Enhanced COM Port), das Programm hat sie allein.</summary>
        Serial,
        /// <summary>Hamlib rigctld (TCP), damit andere Programme das Gerät gleichzeitig nutzen.</summary>
        Rigctld,
        /// <summary>Nur Audio, keine Steuerung (z. B. neben N1MM).</summary>
        None,
    }

    public sealed class Macro
    {
        public string Label { get; set; } = "";
        public string Text { get; set; } = "";
    }

    public sealed class AppSettings
    {
        // ---- Station
        public string MyCall { get; set; } = "DA6NEL";
        public string MyName { get; set; } = "";
        public string MyLocator { get; set; } = "";
        /// <summary>Lizenzklasse A, E oder N (Lizenzwächter wie in CWKey).</summary>
        public string LicenseClass { get; set; } = "A";

        // ---- Funkgerät
        public CatLink Link { get; set; } = CatLink.Serial;
        public string CatPort { get; set; } = "COM5";
        public int CatBaud { get; set; } = 38400;
        public string RigctldHost { get; set; } = "127.0.0.1";
        public int RigctldPort { get; set; } = 4532;
        /// <summary>Beim Verbinden und vor dem Senden auf DATA-LSB stellen.</summary>
        public bool AutoDataLsb { get; set; } = true;

        // ---- Audio
        public string AudioIn { get; set; } = "USB Audio CODEC";
        public string AudioOut { get; set; } = "USB Audio CODEC";
        /// <summary>Sendepegel 0…1 (so einstellen, dass ALC kaum ausschlägt).</summary>
        public double TxLevel { get; set; } = 0.3;

        // ---- RTTY
        public double Mark { get; set; } = 2125;
        public double Shift { get; set; } = 170;
        public double Baud { get; set; } = 45.45;
        public bool Afc { get; set; } = true;
        public bool Reverse { get; set; }
        public bool UnshiftOnSpace { get; set; } = true;
        public bool DeepDecoder { get; set; } = true;
        public bool DeepLowCpu { get; set; }
        /// <summary>Kontextkorrektur (LTRS/FIGS, Rufzeichen, RST) im abgestimmten Text.</summary>
        public bool ContextCorrection { get; set; } = true;
        /// <summary>Leistungsvorschlag beim Senden (RTTY ist Dauerstrich).</summary>
        public int TxPowerW { get; set; } = 50;
        /// <summary>Sicherheitsabschaltung: längste Sendung in Sekunden.</summary>
        public int TxTimeoutS { get; set; } = 180;

        // ---- Makros: drei Ebenen zu je F1–F8 (wie CWKey FT-991A Edition 0.9.9)
        public const int BankCount = 3;
        public const int MacroCount = 24;
        /// <summary>Gewählte Makro-Ebene: 0 Standard, 1 Ragchew, 2 Contest.</summary>
        public int MacroBank { get; set; }
        [JsonIgnore] public bool ContestMode => MacroBank == 2;
        public List<Macro> Macros { get; set; } = DefaultMacros();
        /// <summary>Breite des Wasserfalls (Hz).</summary>
        // ---- CQ-Automatik (wie CWKey 0.9.9): F1 wiederholen mit Hörpause
        public int CqPauseS { get; set; } = 5;
        public int CqMaxCalls { get; set; } = 10;
        public int CqMaxMin { get; set; } = 10;
        public bool CqStopOnAnswer { get; set; } = true;
        /// <summary>Auch F1 der Ebenen 2 und 3 darf wiederholen (sonst nur Ebene 1).</summary>
        public bool CqAllBanks { get; set; }

        public double WaterSpan { get; set; } = 1000;
        /// <summary>Höhe des Wasserfalls in px (Rand ziehen); 0 = passt sich der Fensterhöhe an.</summary>
        public double WaterHeight { get; set; }

        /// <summary>Frequenzanzeige (⚙ › Anzeige): 0 = Nacht-Glas, 1 = Bernstein-LCD, 2 = Bernstein-VFD, 3 = Hell-LCD. Voreingestellt Bernstein-LCD (Daniel, 20.12.).</summary>
        public int FreqLook { get; set; } = 1;
        /// <summary>S-Meter im Kopf (⚙ › Anzeige): 0 = keins (wie bisher), 1 = Zeiger (Bernstein), 2 = LCD-Segmente, 3 = Nacht-Glas, 4 = Flachinstrument. Voreingestellt Zeiger.</summary>
        public int MeterLook { get; set; } = 1;

        // ---- Fenster: beim nächsten Start wieder so wie verlassen
        /// <summary>Größe (geräteunabhängig) und Platz (Bildschirmpixel) des normalen Fensters; Breite 0 = noch nichts gemerkt.</summary>
        public double WinW { get; set; }
        public double WinH { get; set; }
        public int WinX { get; set; }
        public int WinY { get; set; }
        public bool WinMax { get; set; }
        /// <summary>Vollbild (F11).</summary>
        public bool FullScreen { get; set; }

        /// <summary>Die mitgelieferten Makros geben den Rapport aus „RST gesendet“ (einmalige Umstellung in 1.3.2).</summary>
        public bool MacrosUseRst { get; set; }

        public static List<Macro> DefaultMacros() => new()
        {
            // Ebene 1 · Standard
            new() { Label = "CQ", Text = "\nCQ CQ CQ DE {MYCALL} {MYCALL} {MYCALL} PSE K\n" },
            new() { Label = "{MYCALL}", Text = "{MYCALL} {MYCALL} " },
            new() { Label = "599", Text = "\n{CALL} DE {MYCALL} UR {RST} {RST} {NAME} {NAME} BK\n" },
            new() { Label = "73", Text = "\n{CALL} TU 73 DE {MYCALL} SK\n" },
            new() { Label = "Antwort", Text = "\n{CALL} {CALL} DE {MYCALL} {MYCALL} K\n" },
            new() { Label = "Rapport", Text = "\n{CALL} DE {MYCALL} TNX FER CALL UR RST {RST} {RST} NAME {MYNAME} {MYNAME} QTH {LOC} {LOC} HW? {CALL} DE {MYCALL} K\n" },
            new() { Label = "AGN?", Text = " AGN? AGN? " },
            new() { Label = "QRZ?", Text = "\nQRZ? DE {MYCALL} K\n" },
            // Ebene 2 · Ragchew
            new() { Label = "Begrüßung", Text = "\n{CALL} DE {MYCALL} GOOD DAY DR {NAME} TNX FER CALL UR RST {RST} {RST}\n" },
            new() { Label = "Name/QTH", Text = "MY NAME {MYNAME} {MYNAME} QTH {LOC} {LOC}\n" },
            new() { Label = "Station", Text = "RIG FT-991A PWR 100W ANT DIPOLE SOFT RTTY FT-991A EDITION\n" },
            new() { Label = "Wetter", Text = "WX HR CLOUDY TEMP 5C\n" },
            new() { Label = "Übergabe", Text = "\nBTU {CALL} DE {MYCALL} KN\n" },
            new() { Label = "Danke", Text = "\nTNX FER NICE QSO DR {NAME} HPE CUAGN\n" },
            new() { Label = "QSL", Text = "QSL OK VIA BURO LOTW EQSL\n" },
            new() { Label = "Ende", Text = "\n73 ES GL {CALL} DE {MYCALL} SK\n" },
            // Ebene 3 · Contest ({EXCH} = Austausch aus ⚙ › Contest)
            new() { Label = "CQ TEST", Text = "\nCQ TEST {MYCALL} {MYCALL} TEST\n" },
            new() { Label = "{MYCALL}", Text = "{MYCALL} {MYCALL} " },
            new() { Label = "Austausch", Text = "\n{CALL} 599 {EXCH} {EXCH} {CALL}\n" },
            new() { Label = "TU", Text = "\nTU {MYCALL} TEST\n" },
            new() { Label = "{CALL}", Text = "{CALL} " },
            new() { Label = "NR?", Text = " NR? NR? " },
            new() { Label = "AGN?", Text = " AGN? AGN? " },
            new() { Label = "Austausch 2×", Text = " {EXCH} {EXCH} " },
        };

        // ---- Logbuch
        /// <summary>ADIF-Logbuchdatei; leer = %APPDATA%\RTTY-FT991A\rtty-log.adi.</summary>
        public string LogFile { get; set; } = "";
        /// <summary>Ordner für den ADIF-/CSV-Export; leer = jedes Mal frei wählen (Dokumente).</summary>
        public string AdifExportFolder { get; set; } = "";
        public bool QrzOn { get; set; }
        public string QrzApiKey { get; set; } = "";
        /// <summary>QRZ.com XML-Abfrage der Gegenstation (Name, QTH, Locator) im QSO-Assistenten, wie CWKey.</summary>
        public bool QrzLookupOn { get; set; } = true;
        public string QrzUser { get; set; } = "";
        public string QrzPassword { get; set; } = "";
        public bool HrdLogOn { get; set; }
        public string HrdLogCall { get; set; } = "";
        public string HrdLogCode { get; set; } = "";

        // ---- DX-Cluster: öffentlicher Cluster ab Werk, damit Spots auch ohne Log4OM kommen
        public bool ClusterOn { get; set; } = true;
        public string ClusterHost { get; set; } = Spots.ClusterPreset.Default.Host;
        public int ClusterPort { get; set; } = Spots.ClusterPreset.Default.Port;
        /// <summary>
        /// Bis 1.2.0 stand hier ab Werk der Cluster-Server in Log4OM (127.0.0.1:7373). Einmal wird geprüft, ob dort etwas
        /// antwortet; wenn nicht, gilt der öffentliche Cluster. Danach bleibt die Einstellung unangetastet.
        /// </summary>
        public bool ClusterLocalChecked { get; set; }

        // ---- DX-Alarm mit eigener Wunschliste (wie CWKey 0.9.12)
        public bool DxAlertOn { get; set; } = true;
        public bool DxAlertRbn { get; set; } = true;
        /// <summary>Eine Station je Zeile: Rufzeichen (auch mit ? und *), dahinter eine Notiz.</summary>
        public string DxAlertList { get; set; } = "";

        // ---- Aktion mit Sonderstationen (z. B. WWA), wie CWKey 0.9.11
        /// <summary>Alarmleiste und Stationsliste.</summary>
        public bool AwardOn { get; set; } = true;
        /// <summary>Reverse Beacon Network (Skimmer weltweit) als Quelle.</summary>
        public bool AwardRbn { get; set; } = true;
        /// <summary>Zum Ausprobieren: Alarm schon vor dem Beginn der Aktion.</summary>
        public bool AwardPreview { get; set; }
        /// <summary>Zuletzt gewählte Aktion (Dateiname in %APPDATA%\RTTY-FT991A\Aktionen).</summary>
        public string AwardFile { get; set; } = "";
        public double AwardWinW { get; set; } = 720;
        public double AwardWinH { get; set; } = 560;

        // ---- Contest (Ebene 3)
        public string ContestPreset { get; set; } = "okdx";
        public string ContestId { get; set; } = "OK-DX-RTTY";
        public string ContestTitle { get; set; } = "OK DX RTTY Contest";
        public int ContestNr { get; set; } = 1;
        public bool ExchNr { get; set; } = true;
        public bool ExchZone { get; set; }
        public bool ExchTime { get; set; }
        /// <summary>CQ-Zone (DL: 14).</summary>
        public string CqZone { get; set; } = "14";
        public string ExchText { get; set; } = "";
        public int ContestRcvdFields { get; set; } = 1;
        public string ContestPower { get; set; } = "LOW";
        public string ContestFullName { get; set; } = "";
        public string ContestEmail { get; set; } = "";
        /// <summary>ADIF-Datei des laufenden Contests (leer = neue Datei beim ersten QSO).</summary>
        public string ContestFile { get; set; } = "";

        /// <summary>Was wir senden, ohne RST: Nummer (3-stellig), CQ-Zone, Uhrzeit (BARTG), eigener Text.</summary>
        public List<string> ExchangeParts(DateTime? utc = null)
        {
            var p = new List<string>();
            if (ExchNr) p.Add(ContestNr.ToString("D3", System.Globalization.CultureInfo.InvariantCulture));
            if (ExchZone) p.Add(string.IsNullOrWhiteSpace(CqZone) ? "14" : CqZone.Trim());
            if (ExchTime) p.Add((utc ?? DateTime.UtcNow).ToString("HHmm", System.Globalization.CultureInfo.InvariantCulture));
            if (ExchText.Trim().Length > 0) p.Add(ExchText.Trim().ToUpperInvariant());
            return p;
        }

        /// <summary>Vorgabe eines Contests übernehmen (Austausch, Kennung); Nummer und Datei beginnen neu.</summary>
        public void ApplyPreset(Logging.ContestPreset c)
        {
            ContestPreset = c.Key;
            if (c.CabrilloId.Length > 0) ContestId = c.CabrilloId;
            ContestTitle = c.Title;
            ExchNr = c.Nr; ExchZone = c.Zone; ExchTime = c.Time;
            ContestRcvdFields = c.RcvdFields;
            ContestNr = 1;
            ContestFile = "";
        }

        [JsonIgnore]
        public double Space => Mark + Shift;

        // ---- Laden/Speichern

        /// <summary>%APPDATA%\RTTY-FT991A (unter Linux ~/.config/RTTY-FT991A).</summary>
        public static string Folder
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RTTY-FT991A");
                try { Directory.CreateDirectory(d); } catch { }
                return d;
            }
        }

        public static string FilePath => Path.Combine(Folder, "settings.json");

        private static readonly JsonSerializerOptions Json = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
        };

        /// <summary>Was beim Laden schiefging (leer = alles gut); kommt ins rtty-log.txt.</summary>
        [JsonIgnore] public static string LoadInfo { get; private set; } = "";
        /// <summary>Zeitstempel der Datei, wie dieses Programm sie zuletzt gelesen oder geschrieben hat.</summary>
        private static DateTime _stamp;

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var s = FromJson(File.ReadAllText(FilePath));
                    _stamp = File.GetLastWriteTimeUtc(FilePath);
                    LoadInfo = $"Einstellungen geladen ({FilePath}): Frequenzanzeige {s.FreqLook}, S-Meter {s.MeterLook}";
                    return s;
                }
                // neu installiert: ohne Rufzeichen anfangen, damit sich niemand unter fremdem Rufzeichen bei Cluster und RBN anmeldet
                LoadInfo = "Einstellungen: keine Datei, Werkseinstellungen";
                return new AppSettings { MyCall = "" };
            }
            catch (Exception ex)
            {
                // unlesbare Datei nicht still überschreiben: zur Fehlersuche daneben aufheben
                LoadInfo = "Einstellungen NICHT lesbar, Werkseinstellungen: " + ex.Message;
                try { File.Copy(FilePath, FilePath + ".fehler", true); } catch { }
            }
            return new AppSettings();
        }

        /// <summary>
        /// Hat ein anderes Programmfenster (z. B. eine zweite, ältere Version) die Datei seit dem letzten Lesen/Schreiben
        /// geändert? Dann darf das Schließen sie nicht mit alten Werten überschreiben.
        /// </summary>
        public static bool ChangedElsewhere()
        {
            try { return _stamp != default && File.Exists(FilePath) && File.GetLastWriteTimeUtc(FilePath) != _stamp; }
            catch { return false; }
        }

        /// <summary>Liest Einstellungen aus JSON (Datei oder Sicherung). Wirft bei ungültigem Inhalt.</summary>
        public static AppSettings FromJson(string json)
        {
            var s = JsonSerializer.Deserialize<AppSettings>(json, Json)
                    ?? throw new InvalidDataException("Keine Einstellungen in der Datei.");
            // bis 0.1.3 nur eine Ebene: die Ebenen 2 und 3 ab Werk dazu
            var def = DefaultMacros();
            while (s.Macros.Count < MacroCount) s.Macros.Add(def[s.Macros.Count]);
            s.MacroBank = Math.Clamp(s.MacroBank, 0, BankCount - 1);
            // bis 1.3.1 sendeten die mitgelieferten Makros fest „599“: einmal auf {RST} umstellen, selbst geänderte bleiben
            if (!s.MacrosUseRst)
            {
                foreach (int i in new[] { 2, 5, 8 })
                    if (s.Macros[i].Text == def[i].Text.Replace("{RST} {RST}", "599 599")) s.Macros[i].Text = def[i].Text;
                s.MacrosUseRst = true;
            }
            return s;
        }

        public string ToJson() => JsonSerializer.Serialize(this, Json);

        public void Save()
        {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, ToJson());
            File.Move(tmp, FilePath, true);
            try { _stamp = File.GetLastWriteTimeUtc(FilePath); } catch { }
        }

        public AppSettings Clone() => JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, Json), Json)!;
    }
}
