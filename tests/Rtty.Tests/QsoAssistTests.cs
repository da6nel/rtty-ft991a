// RTTY · FT-991A Edition · DA6NEL — QSO-Assistent: Text, eigenes Log, Rapport, Makros
// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.IO;
using QsoAssist;
using Rtty.Logging;
using Rtty.Settings;
using Xunit;

namespace Rtty.Tests
{
    public class QsoAssistTests
    {
        private static readonly string[] Own = { "Daniel", "DA6NEL" };
        private static string? S(Heard? h) => h is { } x ? $"{x.Value} {x.Count}×" : null;

        [Theory]
        [InlineData("UR RST 599 599\r\nNAME PETER", "599 2×")]
        [InlineData("UR RST TOO TOO\r\n", "599 2×")]
        [InlineData("UR TUO 579 BK", "579 2×")]
        [InlineData("UR 5NN", "599 1×")]
        [InlineData("UR TWO RIGS", null)]
        [InlineData("TOO MUCH QRM", null)]
        public void Rapport(string text, string? want) => Assert.Equal(want, S(QsoFacts.Rst(RttyFacts.Prepare(text))));

        [Theory]
        [InlineData("QTH: BAD ISCHL\r\nLOC JN67TR\r\n", "BAD ISCHL 1×")]
        [InlineData("QTH BRAND ERBISDORF\r\nRIG FT991", "BRAND ERBISDORF 1×")]
        [InlineData("QTH DRESDEN DRESDEN HW?", "DRESDEN 2×")]
        [InlineData("QTH FRANKFURT AM MAIN FRANKFURT AM MAIN", "FRANKFURT AM MAIN 2×")]
        public void Qth(string text, string? want) => Assert.Equal(want, S(QsoFacts.Qth(RttyFacts.Prepare(text), Own)));

        [Theory]
        [InlineData("NAME PETER PETER\r\n", "PETER 2×")]
        [InlineData("NAME PETER\nNAME PETEE\nNAME PETER", "PETER 2×")]
        [InlineData("NAME: DANIEL", null)]
        public void Name(string text, string? want) => Assert.Equal(want, S(QsoFacts.Name(RttyFacts.Prepare(text), Own)));

        [Theory]
        [InlineData("QTH JO61UB JO61UB HW?", "JO61UB 2×")]
        [InlineData("LOC JO60PU", null)]
        public void Locator_der_Gegenstation(string text, string? want) => Assert.Equal(want, S(QsoFacts.Locator(RttyFacts.Prepare(text), "JO60PU")));

        [Theory]
        [InlineData("TNX QSO 73 73\r\nDA6NEL DE DL1ABC", true)]
        [InlineData("TNX QSO UE UE DE DL1ABC", true)]
        [InlineData("DE DL1ABC SK", true)]
        [InlineData("UR RST 573 NR 731", false)]
        public void Verabschiedung(string text, bool want) => Assert.Equal(want, QsoFacts.Goodbye(RttyFacts.Prepare(text)));

        [Fact]
        public void Angaben_der_vorigen_Station_zaehlen_nicht()
        {
            string t = "DA6NEL DE OE1XYZ NAME FRITZ QTH WIEN 73\r\nDA6NEL DE DL1ABC DL1ABC NAME PETER";
            Assert.Equal("PETER", QsoFacts.Name(RttyFacts.Prepare(RttyFacts.Since(t, "DL1ABC")), Own)?.Value);
            Assert.Null(QsoFacts.Qth(RttyFacts.Prepare(RttyFacts.Since(t, "DL1ABC")), Own));
            Assert.Equal("", RttyFacts.Since(t, "PA7RA"));
        }

        [Fact]
        public void Rapportvorschlag()
        {
            Assert.Equal(("599", 9), RttyFacts.SuggestRst(-63, 20));
            Assert.Equal(("579", 7), RttyFacts.SuggestRst(-85, 12));
            Assert.Equal(("479", 7), RttyFacts.SuggestRst(-85, 10));
            Assert.Null(RttyFacts.SuggestRst(-85, 7));
            Assert.Null(RttyFacts.SuggestRst(double.NaN, 20));
        }

        [Fact]
        public void Locator_geht_ins_Log_und_kommt_von_dort_zurueck()
        {
            string f = Path.GetTempFileName(), was = MainLog.Custom;
            try
            {
                File.Delete(f); MainLog.Custom = f;
                var t = new DateTime(2026, 11, 1, 18, 0, 0, DateTimeKind.Utc);
                MainLog.Add(new Qso { Call = "DL1ABC/P", FrequencyHz = 7_045_000, StartUtc = t.AddDays(3), EndUtc = t.AddDays(3), Qth = "SASSNITZ", Grid = "JO64UM" });
                MainLog.Add(new Qso { Call = "DL1ABC", FrequencyHz = 3_585_000, StartUtc = t, EndUtc = t, Name = "PETER", Qth = "DRESDEN", Grid = "jo61ub" });
                Assert.Contains("<GRIDSQUARE:6>JO61UB", File.ReadAllText(f));
                Assert.Equal(("PETER", "DRESDEN", "JO61UB"), MainLog.Known("DL1ABC"));
                // portabel: der Name gilt, QTH und Locator von dort
                Assert.Equal(("PETER", "SASSNITZ", "JO64UM"), MainLog.Known("DL1ABC/P"));
                Assert.Equal(("", "", ""), MainLog.Known("OE1XYZ"));
                Assert.Equal("DL1ABC/P", MainLog.Before("DL1ABC")[0].Call);   // neueste zuerst, nicht nach Reihenfolge in der Datei
            }
            finally { MainLog.Custom = was; File.Delete(f); }
        }

        [Fact]
        public void Nur_unveraenderte_Makros_werden_auf_RST_umgestellt()
        {
            var s = new AppSettings();
            s.Macros[2].Text = s.Macros[2].Text.Replace("{RST} {RST}", "599 599");
            s.Macros[5].Text = "MEIN TEXT 599 599";
            string contest = s.Macros[18].Text;
            var r = AppSettings.FromJson(s.ToJson());
            Assert.Contains("UR {RST} {RST}", r.Macros[2].Text);
            Assert.Equal("MEIN TEXT 599 599", r.Macros[5].Text);
            Assert.Equal(contest, r.Macros[18].Text); Assert.Contains("599", contest);
            // danach bleibt, was der Nutzer einträgt
            r.Macros[2].Text = r.Macros[2].Text.Replace("{RST} {RST}", "599 599");
            Assert.Contains("599 599", AppSettings.FromJson(r.ToJson()).Macros[2].Text);
        }
    }
}
