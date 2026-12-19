// SPDX-License-Identifier: GPL-3.0-or-later
using System.Linq;
using Rtty.Decoding;
using Xunit;

namespace Rtty.Tests
{
    public class ContextCorrectorTests
    {
        [Fact]
        public void Lost_LTRS_is_read_back_as_letters()
        {
            var cc = new ContextCorrector();
            var input = H.Voted("QRZ", fig: true);
            Assert.Equal("14\"", new string(input.Select(v => v.C).ToArray()));
            Assert.Equal("QRZ", cc.CorrectAll(input));
        }

        [Fact]
        public void Lost_LTRS_keeps_original_visible()
        {
            var cc = new ContextCorrector();
            var shown = H.Voted("CQ", fig: true).SelectMany(cc.Feed).ToList();
            shown.AddRange(cc.FlushWord());
            Assert.Equal("CQ", new string(shown.Select(s => s.C).ToArray()));
            Assert.All(shown, s => Assert.True(s.Corrected));
            Assert.Contains("gelesen", shown[0].Note);
        }

        [Fact]
        public void Real_figures_stay_figures()
        {
            var cc = new ContextCorrector();
            Assert.Equal("599 73 14085", cc.CorrectAll(H.Voted("599 73 14085")));
        }

        [Theory]
        [InlineData("599-14-14-14")]   // echter Contest-Austausch (OK DX RTTY, Mitschnitt vom FT-991A)
        [InlineData("599-14-14-")]
        [InlineData("1FS")]
        public void Contest_exchange_stays_figures(string t)
        {
            var cc = new ContextCorrector();
            Assert.Equal(t, cc.CorrectAll(H.Voted(t)));
        }

        [Fact]
        public void Lost_FIGS_after_UR_gives_digits()
        {
            var cc = new ContextCorrector();
            // «UR TOO» – 599 kam in Buchstabenlage an (5=T, 9=O)
            Assert.Equal("UR 599", cc.CorrectAll(H.Voted("UR TOO")));
        }

        [Fact]
        public void Normal_text_is_untouched()
        {
            var cc = new ContextCorrector();
            const string t = "CQ CQ DE DA6NEL DA6NEL PSE K";
            Assert.Equal(t, cc.CorrectAll(H.Voted(t)));
        }

        [Fact]
        public void Uncertain_char_in_known_call_is_fixed()
        {
            var cc = new ContextCorrector();
            cc.KnownCalls.Add("DL1ABC");
            // «DL1ABX», das X war unsicher, zweite Wahl C
            var w = H.Voted("DL1ABX", uncertain: ".....?", alternatives: "C");
            Assert.Equal("DL1ABC", cc.CorrectAll(w));
        }

        [Fact]
        public void Disabled_corrector_changes_nothing()
        {
            var cc = new ContextCorrector { Enabled = false };
            Assert.Equal(":1", cc.CorrectAll(H.Voted("CQ", fig: true)));
        }

        [Theory]
        [InlineData("DA6NEL", true)]
        [InlineData("DL1ABC", true)]
        [InlineData("TEST", false)]
        [InlineData("599", false)]
        public void Call_shape(string w, bool call)
        {
            Assert.Equal(call, new ContextCorrector().IsCall(w));
        }
    }
}
