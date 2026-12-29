// RTTY · FT-991A Edition · DA6NEL — Logbuch als ADIF-Datei (jeder Logger kann sie einlesen)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        private static (string path, DateTime stamp, List<LogEntry> list)? _cache;

        /// <summary>Alle Einträge (zwischengespeichert, neu gelesen wenn sich die Datei ändert); älteste zuerst.</summary>
        public static List<LogEntry> Entries()
        {
            try
            {
                string p = FilePath;
                if (!File.Exists(p)) return new();
                var st = File.GetLastWriteTimeUtc(p);
                if (_cache is { } c && c.path == p && c.stamp == st) return c.list;
                var list = LogBook.Load(p).Entries;
                _cache = (p, st, list);
                return list;
            }
            catch { return new(); }
        }

        /// <summary>Frühere QSOs mit diesem Rufzeichen (für „Schon gearbeitet“, „Neu auf 80 m“).</summary>
        public static List<LogEntry> Worked(string call)
        {
            call = (call ?? "").Trim().ToUpperInvariant();
            return Entries().FindAll(e => e.Call == call);
        }

        /// <summary>Frühere QSOs mit dieser Station, auch portabel (DL1ABC/P), neueste zuerst.</summary>
        public static List<LogEntry> Before(string call)
        {
            string b = Base(call);
            if (b.Length == 0) return new();
            var l = Entries().FindAll(e => Base(e.Call) == b);
            l.Reverse();   // bei gleicher Zeit gilt der spätere Eintrag
            return l.OrderByDescending(e => e.Utc).ToList();
        }

        /// <summary>
        /// Was aus früheren QSOs über die Station bekannt ist, jeweils die neueste Angabe. Der Name gilt auch für /P und /M;
        /// QTH und Locator nur bei genau diesem Rufzeichen, denn unterwegs sind sie andere.
        /// </summary>
        public static (string Name, string Qth, string Grid) Known(string call)
        {
            string c = (call ?? "").Trim().ToUpperInvariant();
            var all = Before(c);
            var same = all.Where(e => e.Call == c).ToList();
            static string First(IEnumerable<string> v) => v.FirstOrDefault(x => x.Trim().Length > 0) ?? "";
            return (First(all.Select(e => e.Name)), First(same.Select(e => e.Qth)), First(same.Select(e => e.Locator)));
        }

        /// <summary>Rufzeichen ohne Zusätze: DL1ABC/P → DL1ABC, OE/DL1ABC → DL1ABC.</summary>
        public static string Base(string call)
        {
            string best = "";
            foreach (var p in (call ?? "").Trim().ToUpperInvariant().Split('/', StringSplitOptions.RemoveEmptyEntries))
                if (p.Length > best.Length) best = p;
            return best;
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
