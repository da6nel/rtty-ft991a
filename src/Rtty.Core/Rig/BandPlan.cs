// Aus CWKey FT-991A Edition 0.9.9 übernommen (Lizenzwächter)
// CWKey FT-991A Edition (DA6NEL) — Bandplan für die Bandauswahl
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;

namespace Rtty.Rig
{
    /// <summary>Ein Amateurfunkband mit Grenzen, CW-Bereich (IARU Region 1) und Startfrequenz für CW.</summary>
    public sealed record Band(string Name, long LowHz, long HighHz, long CwLowHz, long CwHighHz, long DefaultHz)
    {
        public bool Contains(long hz) => hz >= LowHz && hz <= HighHz;
        public bool InCw(long hz) => hz >= CwLowHz && hz <= CwHighHz;
    }

    /// <summary>Wo eine Frequenz im Bandplan liegt.</summary>
    public enum BandZone { Outside, Cw, Other }

    /// <summary>Bänder des FT-991A von 160 m bis 70 cm mit den CW-Bereichen nach IARU-Region-1-Bandplan.</summary>
    public static class BandPlan
    {
        public static readonly IReadOnlyList<Band> Bands = new[]
        {
            new Band("160 m", 1_810_000, 2_000_000, 1_810_000, 1_838_000, 1_830_000),
            new Band("80 m", 3_500_000, 3_800_000, 3_500_000, 3_570_000, 3_530_000),
            new Band("60 m", 5_351_500, 5_366_500, 5_351_500, 5_354_000, 5_353_000),
            new Band("40 m", 7_000_000, 7_200_000, 7_000_000, 7_040_000, 7_025_000),
            new Band("30 m", 10_100_000, 10_150_000, 10_100_000, 10_130_000, 10_118_000),
            new Band("20 m", 14_000_000, 14_350_000, 14_000_000, 14_070_000, 14_030_000),
            new Band("17 m", 18_068_000, 18_168_000, 18_068_000, 18_095_000, 18_080_000),
            new Band("15 m", 21_000_000, 21_450_000, 21_000_000, 21_070_000, 21_030_000),
            new Band("12 m", 24_890_000, 24_990_000, 24_890_000, 24_915_000, 24_900_000),
            new Band("10 m", 28_000_000, 29_700_000, 28_000_000, 28_070_000, 28_030_000),
            new Band("6 m", 50_000_000, 52_000_000, 50_000_000, 50_100_000, 50_090_000),
            new Band("2 m", 144_000_000, 146_000_000, 144_000_000, 144_100_000, 144_050_000),
            new Band("70 cm", 430_000_000, 440_000_000, 432_000_000, 432_100_000, 432_050_000),
        };

        /// <summary>Das Band, in dem die Frequenz liegt, oder null.</summary>
        public static Band? Find(long hz)
        {
            foreach (var b in Bands) if (b.Contains(hz)) return b;
            return null;
        }

        public static Band? ByName(string? name)
        {
            foreach (var b in Bands) if (string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase)) return b;
            return null;
        }

        public static BandZone Zone(long hz)
        {
            var b = Find(hz);
            if (b == null) return BandZone.Outside;
            return b.InCw(hz) ? BandZone.Cw : BandZone.Other;
        }

        /// <summary>
        /// RTTY-/Digimode-Bereiche (schmalbandige Digitalarten) nach IARU-Region-1-HF-Bandplan 2020, je Band.
        /// 60 m hat keinen eigenen Bereich. Contests weichen oft aus (z. B. 40 m bis 7.100), das zeigt die Anzeige nur als Hinweis.
        /// </summary>
        private static readonly Dictionary<string, (long Low, long High)> RttySeg = new()
        {
            ["160 m"] = (1_838_000, 1_843_000),
            ["80 m"] = (3_570_000, 3_600_000),
            ["40 m"] = (7_040_000, 7_050_000),
            ["30 m"] = (10_130_000, 10_150_000),
            ["20 m"] = (14_070_000, 14_099_000),
            ["17 m"] = (18_095_000, 18_109_000),
            ["15 m"] = (21_070_000, 21_110_000),
            ["12 m"] = (24_915_000, 24_929_000),
            ["10 m"] = (28_070_000, 28_190_000),
            ["6 m"] = (50_300_000, 50_400_000),
        };

        /// <summary>RTTY-Bereich des Bandes oder null.</summary>
        public static (long Low, long High)? RttyRange(Band b) => RttySeg.TryGetValue(b.Name, out var r) ? r : null;

        /// <summary>Liegt das Mark-Signal (HF) im RTTY-Bereich? null = Band ohne RTTY-Bereich oder außerhalb der Bänder.</summary>
        public static bool? InRtty(long hz)
        {
            var b = Find(hz);
            if (b == null || RttyRange(b) is not { } r) return null;
            return hz >= r.Low && hz <= r.High;
        }

        /// <summary>Lage im Band von 0 (untere Grenze) bis 1 (obere Grenze).</summary>
        public static double Position(Band b, long hz) => Math.Clamp((hz - b.LowHz) / (double)Math.Max(1, b.HighHz - b.LowHz), 0, 1);

        /// <summary>MHz mit drei Stellen: 7040000 → «7.040».</summary>
        public static string Mhz(long hz) => (hz / 1e6).ToString("0.000", CultureInfo.InvariantCulture);
    }
}
