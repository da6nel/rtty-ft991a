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

        public List<Macro> Macros { get; set; } = DefaultMacros();

        public static List<Macro> DefaultMacros() => new()
        {
            new() { Label = "CQ", Text = "\nCQ CQ CQ DE {MYCALL} {MYCALL} {MYCALL} PSE K\n" },
            new() { Label = "{MYCALL}", Text = "{MYCALL} {MYCALL} " },
            new() { Label = "599", Text = "\n{CALL} DE {MYCALL} UR 599 599 {NAME} {NAME} BK\n" },
            new() { Label = "73", Text = "\n{CALL} TU 73 DE {MYCALL} SK\n" },
            new() { Label = "Antwort", Text = "\n{CALL} {CALL} DE {MYCALL} {MYCALL} K\n" },
            new() { Label = "Rapport", Text = "\n{CALL} DE {MYCALL} TNX FER CALL UR RST 599 599 NAME {MYNAME} {MYNAME} QTH {LOC} {LOC} HW? {CALL} DE {MYCALL} K\n" },
            new() { Label = "AGN?", Text = " AGN? AGN? " },
            new() { Label = "QRZ?", Text = "\nQRZ? DE {MYCALL} K\n" },
        };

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

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json);
                    if (s != null)
                    {
                        while (s.Macros.Count < 8) s.Macros.Add(new Macro());
                        return s;
                    }
                }
            }
            catch { }
            return new AppSettings();
        }

        public void Save()
        {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            File.Move(tmp, FilePath, true);
        }

        public AppSettings Clone() => JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, Json), Json)!;
    }
}
