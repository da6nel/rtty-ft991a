using Rtty.Rig;
using Xunit;

namespace Rtty.Tests
{
    public class BandPlanTests
    {
        [Theory]
        [InlineData(3_590_000, true)]
        [InlineData(3_540_000, false)]
        [InlineData(14_085_000, true)]
        [InlineData(14_110_000, false)]
        [InlineData(7_045_000, true)]
        public void RttyBereich(long hz, bool inside) => Assert.Equal(inside, BandPlan.InRtty(hz));

        [Fact]
        public void SechzigMeterOhneBereich() => Assert.Null(BandPlan.InRtty(5_360_000));
    }
}
