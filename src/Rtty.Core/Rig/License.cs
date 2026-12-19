// Aus CWKey FT-991A Edition 0.9.9 übernommen (Lizenzwächter)
// CWKey FT-991A Edition (DA6NEL) — Lizenzwächter: welche Frequenzen und Leistungen die Zeugnisklasse erlaubt
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;

namespace Rtty.Rig
{
    /// <summary>Ein Frequenzbereich mit der höchsten erlaubten Leistung (W PEP bzw. ERP).</summary>
    public sealed record LicenseRange(long LowHz, long HighHz, int MaxW)
    {
        public bool Contains(long hz) => hz >= LowHz && hz <= HighHz;
    }

    /// <summary>Ergebnis der Prüfung einer Sendefrequenz.</summary>
    public sealed record LicenseCheck(bool Allowed, int MaxW, bool AmateurBand, string ClassName)
    {
        /// <summary>Keine Klasse gewählt: nichts wird geprüft.</summary>
        public bool Unset => ClassName.Length == 0;
    }

    /// <summary>
    /// Frequenzbereiche je Zeugnisklasse nach AFuV Anlage 1 (Stand 24.06.2024), beschränkt auf die Bänder des FT-991A
    /// (160 m bis 70 cm). Klasse A: alle Amateurfunkbänder; Klasse E: 160 m, 80 m, 15 m, 10 m, 2 m, 70 cm;
    /// Klasse N: 10 m, 2 m, 70 cm. Die Leistungen sind die Höchstwerte der Anlage (A mit 750 W, das FT-991A kann 100 W).
    /// </summary>
    public static class License
    {
        public static readonly string[] Classes = { "A", "E", "N" };

        private static readonly LicenseRange[] A =
        {
            new(1_810_000, 1_850_000, 750), new(1_850_000, 1_890_000, 75), new(1_890_000, 2_000_000, 10),
            new(3_500_000, 3_800_000, 750), new(5_351_500, 5_366_500, 15), new(7_000_000, 7_200_000, 750),
            new(10_100_000, 10_150_000, 150), new(14_000_000, 14_350_000, 750), new(18_068_000, 18_168_000, 750),
            new(21_000_000, 21_450_000, 750), new(24_890_000, 24_990_000, 750), new(28_000_000, 29_700_000, 750),
            new(50_000_000, 50_400_000, 750), new(50_400_000, 52_000_000, 25),
            new(144_000_000, 146_000_000, 750), new(430_000_000, 440_000_000, 750),
        };

        private static readonly LicenseRange[] E =
        {
            new(1_810_000, 1_850_000, 100), new(1_850_000, 1_890_000, 75), new(1_890_000, 2_000_000, 10),
            new(3_500_000, 3_800_000, 100), new(21_000_000, 21_450_000, 100), new(28_000_000, 29_700_000, 100),
            new(144_000_000, 146_000_000, 75), new(430_000_000, 440_000_000, 75),
        };

        private static readonly LicenseRange[] N =
        {
            new(28_000_000, 29_700_000, 10), new(144_000_000, 146_000_000, 10), new(430_000_000, 440_000_000, 10),
        };

        public static string Normalize(string? cls)
        {
            string c = (cls ?? "").Trim().ToUpperInvariant();
            return c is "A" or "E" or "N" ? c : "";
        }

        public static IReadOnlyList<LicenseRange> Ranges(string? cls) => Normalize(cls) switch
        {
            "A" => A,
            "E" => E,
            "N" => N,
            _ => Array.Empty<LicenseRange>(),
        };

        /// <summary>Darf mit dieser Klasse auf <paramref name="hz"/> gesendet werden, und mit wie viel Watt?</summary>
        public static LicenseCheck Check(string? cls, long hz)
        {
            string c = Normalize(cls);
            bool ham = BandPlan.Find(hz) != null;
            if (c.Length == 0) return new LicenseCheck(true, 0, ham, "");
            int max = 0;
            bool ok = false;
            // an einer Teilbereichsgrenze (1850 kHz) gilt die kleinere Leistung
            foreach (var r in Ranges(c))
                if (r.Contains(hz)) { max = ok ? Math.Min(max, r.MaxW) : r.MaxW; ok = true; }
            return new LicenseCheck(ok, ok ? max : 0, ham, c);
        }

        /// <summary>Darf die Klasse auf diesem Band überhaupt senden (irgendwo im Band)?</summary>
        public static bool BandAllowed(string? cls, Band b)
        {
            if (Normalize(cls).Length == 0) return true;
            foreach (var r in Ranges(cls))
                if (r.HighHz > b.LowHz && r.LowHz < b.HighHz) return true;
            return false;
        }

        /// <summary>Höchste Leistung der Klasse irgendwo im Band (für die Marke am Leistungsregler).</summary>
        public static int BandMaxW(string? cls, Band b)
        {
            int m = 0;
            foreach (var r in Ranges(cls))
                if (r.HighHz > b.LowHz && r.LowHz < b.HighHz) m = Math.Max(m, r.MaxW);
            return m;
        }
    }
}
