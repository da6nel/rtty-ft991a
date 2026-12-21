// RTTY · FT-991A Edition · DA6NEL — RTTY-Meldungen aus Reverse Beacon Network und DX-Cluster (für Aktionen wie den WWA)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Rtty.Logging;
using Rtty.Rig;

namespace Rtty.Spots
{
    /// <summary>
    /// Merkt sich je Rufzeichen und Band die letzte RTTY-Meldung. <see cref="ClusterClient"/> behält nur die letzte Meldung je
    /// Rufzeichen: Ist eine Sonderstation gleichzeitig in CW zu hören, ginge die RTTY-Meldung dort verloren.
    /// </summary>
    public sealed class RttySpots
    {
        private static readonly TimeSpan Keep = TimeSpan.FromMinutes(30);
        private static readonly Regex RttyWord = new(@"\bRTTY\d*\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex OtherMode = new(@"\b(CW|FT8|FT4|FT2|B?PSK\d*|SSB|USB|LSB|AM|FM|JT65|JT9|MSK\d*|JS8|OLIVIA|SSTV)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        /// <summary>FT8/FT4-Frequenzen innerhalb der Digi-Bereiche (kHz, je 3 kHz breit): ohne „RTTY“ im Text kein RTTY.</summary>
        private static readonly int[] FtKhz = { 3573, 3575, 7047, 14074, 14080, 21074, 28074, 28180 };

        private readonly object _lock = new();
        private readonly Dictionary<string, (ClusterSpot Spot, string Source)> _spots = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>RTTY? Sagt der Text nichts zur Betriebsart, entscheidet der RTTY-Bereich im Bandplan.</summary>
        public static bool IsRtty(string comment, long hz)
        {
            if (RttyWord.IsMatch(comment)) return true;
            if (OtherMode.IsMatch(comment) || BandPlan.InRtty(hz) != true) return false;
            return !FtKhz.Any(k => hz >= k * 1000L && hz < (k + 3) * 1000L);
        }

        /// <summary>Meldung aufnehmen (aus dem Netzwerk-Thread); andere Betriebsarten werden übergangen.</summary>
        public void Add(ClusterSpot s, string source)
        {
            if (!IsRtty(s.Comment, s.FrequencyHz)) return;
            lock (_lock)
            {
                if (_spots.Count > 2000)
                    foreach (var k in _spots.Where(p => s.Utc - p.Value.Spot.Utc > Keep).Select(p => p.Key).ToList()) _spots.Remove(k);
                _spots[s.Call + "|" + Adif.Band(s.FrequencyHz)] = (s, source);
            }
        }

        /// <summary>Meldungen seit <paramref name="since"/>.</summary>
        public List<(ClusterSpot Spot, string Source)> Recent(DateTime since)
        {
            lock (_lock) return _spots.Values.Where(x => x.Spot.Utc >= since).ToList();
        }
    }
}
