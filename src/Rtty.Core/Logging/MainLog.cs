// RTTY · FT-991A Edition · DA6NEL — Logbuch als ADIF-Datei (jeder Logger kann sie einlesen)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Rtty.Logging
{
    public static class MainLog
    {
        public static string DefaultPath => Path.Combine(Settings.AppSettings.Folder, "rtty-log.adi");

        /// <summary>In den Einstellungen gewählte Datei (leer = Standard).</summary>
        public static string Custom { get; set; } = "";

        public static string FilePath => string.IsNullOrWhiteSpace(Custom) ? DefaultPath : Custom.Trim();

        public static void Add(Qso q)
        {
            string? dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            if (!File.Exists(FilePath)) File.WriteAllText(FilePath, Adif.Header);
            Adif.AppendToFile(Adif.Record(q), FilePath);
        }

        /// <summary>Alle Rufzeichen im Logbuch (für die Kontextkorrektur und „schon gearbeitet“).</summary>
        public static HashSet<string> Calls()
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(FilePath)) return set;
                foreach (Match m in Regex.Matches(File.ReadAllText(FilePath), @"<CALL:\d+>([A-Z0-9/]+)", RegexOptions.IgnoreCase))
                    set.Add(m.Groups[1].Value.ToUpperInvariant());
            }
            catch { }
            return set;
        }
    }
}
