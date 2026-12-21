// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using System.Linq;
using Rtty.Logging;
using Rtty.Spots;
using Xunit;

namespace Rtty.Tests
{
    public class AwardTests
    {
        [Fact]
        public void WwaVorgabeFuerRtty()
        {
            var a = AwardAction.WwaJan2027();
            Assert.Equal(96, a.Stations.Count);
            Assert.Equal(96, a.Stations.Select(s => s.Call).Distinct().Count());
            Assert.Equal(new[] { "RTTY" }, a.Modes);
            Assert.Equal(5, a.PointsFor("RTTY"));
            Assert.Equal(new[] { 400, 800, 1500 }, a.Levels);
            Assert.False(a.IsRunning(new DateTime(2026, 12, 31, 23, 59, 59, DateTimeKind.Utc)));
            Assert.True(a.IsRunning(new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.True(a.IsRunning(new DateTime(2027, 1, 31, 23, 59, 59, DateTimeKind.Utc)));
            Assert.False(a.IsRunning(new DateTime(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.Equal("Deutschland", a.Match("da0wwa/p")!.Country);
            Assert.Null(a.Match("DA6NEL"));
        }

        [Theory]
        [InlineData("RTTY 15 dB 45 BPS CQ", 14_085_000, true)]
        [InlineData("CW 15 dB 25 WPM CQ", 14_085_000, false)]
        [InlineData("RTTY CQ", 7_085_000, true)]      // außerhalb des Bandplans, aber ausdrücklich RTTY
        [InlineData("tnx 73", 14_085_000, true)]      // nichts angegeben: RTTY-Bereich zählt
        [InlineData("tnx 73", 14_074_500, false)]     // FT8-Frequenz
        [InlineData("tnx 73", 14_025_000, false)]
        [InlineData("FT8 -10 dB", 21_091_000, false)]
        public void NurRttyMeldungen(string comment, long hz, bool rtty) => Assert.Equal(rtty, RttySpots.IsRtty(comment, hz));

        [Fact]
        public void CwMeldungVerdraengtRttyNicht()
        {
            var sp = new RttySpots();
            var now = DateTime.UtcNow;
            foreach (var line in new[]
            {
                "DX de K1TTT-#:   14085.0  DA0WWA         RTTY   15 dB  45 BPS  CQ      1234Z",
                "DX de K1TTT-#:   21085.0  DA0WWA         RTTY   12 dB  45 BPS  CQ      1234Z",
                "DX de K1TTT-#:   14020.0  DA0WWA         CW     15 dB  25 WPM  CQ      1235Z",
            }) sp.Add(ClusterClient.Parse(line, now)!, "RBN");
            Assert.Equal(new long[] { 14_085_000, 21_085_000 }, sp.Recent(now.AddMinutes(-15)).Select(x => x.Spot.FrequencyHz).OrderBy(x => x));
            Assert.Empty(sp.Recent(now.AddMinutes(1)));
        }

        [Fact]
        public void DateiAusCwkeyWirdRtty()
        {
            string f = Path.Combine(Path.GetTempPath(), "wwa-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var a = AwardAction.WwaJan2027();
                a.Modes = new() { "CW" }; a.Levels = new() { 500, 2000, 4000 };
                a.Save(f);
                var b = AwardAction.Load(f);
                Assert.Equal(new[] { "RTTY" }, b.Modes);
                Assert.Equal(new[] { 400, 800, 1500 }, b.Levels);
                Assert.Equal(96, b.Stations.Count);
                Assert.Equal(DateTimeKind.Utc, b.FromUtc.Kind);
            }
            finally { File.Delete(f); }
        }

        [Fact]
        public void TeamseiteEinfuegen()
        {
            var a = AwardAction.WwaJan2027();
            Assert.Equal(1, a.MergePasted("Germany\nDA0WWA\nIceland\nTF1WWA"));
            Assert.Equal("Iceland", a.Match("TF1WWA")!.Country);
        }
    }
}
