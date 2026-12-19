// SPDX-License-Identifier: GPL-3.0-or-later
using Rtty.Rig;
using Xunit;

namespace Rtty.Tests
{
    public class CatTests
    {
        [Fact]
        public void Answers_update_state()
        {
            using var r = new Ft991Cat("COM_TEST");
            r.OnAnswer("ID0670");
            r.OnAnswer("FA014085000");
            r.OnAnswer("MD08");
            r.OnAnswer("TX1");
            Assert.Equal(14_085_000, r.FreqA);
            Assert.Equal('8', r.ModeCode);
            Assert.True(r.Trx);
            Assert.Contains("991", r.Device);
        }

        [Fact]
        public void Garbage_and_question_marks_are_ignored()
        {
            using var r = new Ft991Cat("COM_TEST");
            r.OnAnswer("?");
            r.OnAnswer("FAxyz");
            Assert.Equal(0, r.FreqA);
        }

        [Fact]
        public void Data_lsb_is_lower_sideband()
        {
            Assert.True(YaesuCat.IsLowerSideband('8'));
            Assert.False(YaesuCat.IsLowerSideband('C'));
        }

        [Fact]
        public void Set_freq_command()
        {
            Assert.Equal("FA014085000;", YaesuCat.SetFreq('A', 14_085_000));
        }
    }
}
