// RTTY · FT-991A Edition · DA6NEL (aus CWKey FT-991A Edition übernommen) — Maidenhead-Locator, Entfernung und Richtung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace Rtty.Logging
{
    /// <summary>Maidenhead-Locator (JO60PU) in Koordinaten, Entfernung (Großkreis) und Richtung.</summary>
    public static class Locator
    {
        /// <summary>Mitte des Locator-Feldes (4, 6 oder 8 Stellen). false bei ungültigem Locator.</summary>
        public static bool TryParse(string? loc, out double lat, out double lon)
        {
            lat = lon = 0;
            string l = (loc ?? "").Trim().ToUpperInvariant();
            if (l.Length < 4 || l.Length % 2 != 0 || l.Length > 8) return false;
            if (l[0] < 'A' || l[0] > 'R' || l[1] < 'A' || l[1] > 'R' || !char.IsDigit(l[2]) || !char.IsDigit(l[3])) return false;
            lon = (l[0] - 'A') * 20 - 180 + (l[2] - '0') * 2;
            lat = (l[1] - 'A') * 10 - 90 + (l[3] - '0');
            double w = 2, h = 1;
            if (l.Length >= 6)
            {
                if (l[4] < 'A' || l[4] > 'X' || l[5] < 'A' || l[5] > 'X') return false;
                w /= 24; h /= 24;
                lon += (l[4] - 'A') * w; lat += (l[5] - 'A') * h;
            }
            if (l.Length == 8)
            {
                if (!char.IsDigit(l[6]) || !char.IsDigit(l[7])) return false;
                w /= 10; h /= 10;
                lon += (l[6] - '0') * w; lat += (l[7] - '0') * h;
            }
            lon += w / 2; lat += h / 2;
            return true;
        }

        public static bool IsValid(string? loc) => TryParse(loc, out _, out _);

        /// <summary>Entfernung in km und Richtung in Grad (0 = Nord) von Punkt 1 nach Punkt 2.</summary>
        public static (double km, double deg) DistanceBearing(double lat1, double lon1, double lat2, double lon2)
        {
            const double R = 6371.0;
            double p1 = Rad(lat1), p2 = Rad(lat2), dl = Rad(lon2 - lon1);
            double a = Math.Sin((p2 - p1) / 2) * Math.Sin((p2 - p1) / 2) + Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2) * Math.Sin(dl / 2);
            double km = 2 * R * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0, 1 - a)));
            double y = Math.Sin(dl) * Math.Cos(p2);
            double x = Math.Cos(p1) * Math.Sin(p2) - Math.Sin(p1) * Math.Cos(p2) * Math.Cos(dl);
            double deg = (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360;
            return (km, deg);
        }

        private static double Rad(double d) => d * Math.PI / 180;
    }
}
