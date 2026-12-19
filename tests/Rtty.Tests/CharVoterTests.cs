// SPDX-License-Identifier: GPL-3.0-or-later
using System.Linq;
using Rtty.Decoding;
using Xunit;

namespace Rtty.Tests
{
    public class CharVoterTests
    {
        private static string Text(System.Collections.Generic.IEnumerable<VotedChar> v) => new(v.Select(c => c.C).ToArray());

        [Fact]
        public void Agreeing_decoders_give_same_text()
        {
            var v = new CharVoter { DeepActive = false };
            v.Add(H.Stream("CQ DE DA6NEL", 1.0, DecoderId.A));
            v.Add(H.Stream("CQ DE DA6NEL", 1.0, DecoderId.B));
            var o = v.Drain(100, final: true);
            Assert.Equal("CQ DE DA6NEL", Text(o));
            Assert.DoesNotContain(o, c => c.Uncertain);
        }

        [Fact]
        public void Two_against_one_wins_and_is_shown_as_overruled()
        {
            var v = new CharVoter { DeepActive = false, Weights = VoterWeights.Default with { Backbone = false } };
            v.Add(H.Stream("TEST", 1.0, DecoderId.A));
            v.Add(H.Stream("TEST", 1.0, DecoderId.B));
            v.Add(H.Stream("TXST", 1.0, DecoderId.C));
            var o = v.Drain(100, final: true);
            Assert.Equal("TEST", Text(o));
            Assert.True(o[1].Overruled(DecoderId.C));
        }

        [Fact]
        public void Disagreement_marks_char_uncertain()
        {
            var v = new CharVoter { DeepActive = false };
            v.Add(H.Stream("ABC", 1.0, DecoderId.A, conf: 120));
            v.Add(H.Stream("AXC", 1.0, DecoderId.B, conf: 120));
            var o = v.Drain(100, final: true);
            Assert.Equal(3, o.Count);
            Assert.True(o[1].Uncertain);
            Assert.False(o[0].Uncertain);
        }

        [Fact]
        public void Deep_decoder_is_backbone_when_active()
        {
            var v = new CharVoter { DeepActive = true, DeepLag = 2 };
            v.Add(H.Stream("RYRYRY", 1.0, DecoderId.A, conf: 150));
            v.Add(H.Stream("RYRYRY", 1.0, DecoderId.B, conf: 150));
            v.Add(H.Stream("RYRTRY", 1.0 + CharVoter.DefaultDeepOffset, DecoderId.C, conf: 230));
            var o = v.Drain(100, final: true);
            Assert.Equal(6, o.Count);
        }

        [Fact]
        public void Chars_are_held_until_hold_time()
        {
            var v = new CharVoter { DeepActive = false };
            v.Add(H.Stream("AB", 10.0, DecoderId.A));
            Assert.Empty(v.Drain(10.2));
            Assert.Equal("AB", Text(v.Drain(11.5)));
        }
    }
}
