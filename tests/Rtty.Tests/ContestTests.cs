// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using Rtty.Logging;
using Rtty.Settings;
using Xunit;

namespace Rtty.Tests
{
    public class ContestTests
    {
        private static readonly DateTime T = new(2026, 12, 19, 17, 30, 0, DateTimeKind.Utc);

        [Fact]
        public void Cabrillo_line_uses_mode_RY()
        {
            var q = new ContestQso(T, 3_587_785, "S53P", "599", "042", "599", "123", 42);
            string l = ContestLog.QsoLine(q, "DA6NEL", 1, 1);
            Assert.Equal("QSO:  3588 RY 2026-12-19 1730 DA6NEL        599 042  S53P          599 123", l);
        }

        [Fact]
        public void Cabrillo_fills_missing_parts_with_dash()
        {
            var q = new ContestQso(T, 14_085_000, "W1AW", "599", "14", "599", "5", 0);
            string l = ContestLog.QsoLine(q, "DA6NEL", 1, 2);
            Assert.EndsWith("W1AW          599 5    -", l);
        }

        [Fact]
        public void Cabrillo_has_header_and_end()
        {
            var h = new CabrilloHeader { Contest = "OK-DX-RTTY", Callsign = "DA6NEL" };
            string c = ContestLog.ToCabrillo(h, new[] { new ContestQso(T, 3_588_000, "OK1A", "599", "001", "599", "002", 1) }, 1, 1);
            Assert.StartsWith("START-OF-LOG: 3.0\r\n", c);
            Assert.Contains("CONTEST: OK-DX-RTTY\r\n", c);
            Assert.Contains("CATEGORY-MODE: RTTY\r\n", c);
            Assert.EndsWith("END-OF-LOG:\r\n", c);
        }

        [Fact]
        public void Dupe_per_band_and_roundtrip_through_file()
        {
            string f = Path.Combine(Path.GetTempPath(), $"rtty-contest-{Guid.NewGuid():N}.adi");
            try
            {
                var log = new ContestLog(f);
                log.Add(new ContestQso(T, 3_588_000, "DL1ABC/P", "599", "001", "599", "017", 1), "DA6NEL", "OK-DX-RTTY");
                Assert.True(log.IsDupe("DL1ABC", 3_590_000));
                Assert.False(log.IsDupe("DL1ABC", 7_040_000));
                var again = ContestLog.Load(f);
                Assert.Single(again.Qsos);
                Assert.Equal("017", again.Qsos[0].ExchRcvd);
                Assert.Equal(1, again.Qsos[0].Nr);
            }
            finally { File.Delete(f); }
        }

        [Fact]
        public void Exchange_parts_follow_preset()
        {
            var s = new AppSettings();
            s.ApplyPreset(ContestPreset.Find("cqww"));
            Assert.Equal(new[] { "14" }, s.ExchangeParts(T));
            s.ApplyPreset(ContestPreset.Find("bartg"));
            s.ContestNr = 7;
            Assert.Equal(new[] { "007", "1730" }, s.ExchangeParts(T));
            Assert.Equal("BARTG-RTTY", s.ContestId);
        }

        [Fact]
        public void Default_macros_have_three_banks()
        {
            var m = AppSettings.DefaultMacros();
            Assert.Equal(AppSettings.MacroCount, m.Count);
            Assert.Contains("{EXCH}", m[16 + 2].Text);
        }
    }
}
