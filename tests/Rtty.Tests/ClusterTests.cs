using Rtty.Spots;
using Xunit;

namespace Rtty.Tests
{
    public class ClusterTests
    {
        [Fact]
        public void SpotZeileLesen()
        {
            var s = ClusterClient.Parse("DX de DL1ABC:     3588.2  OK1MSL       RTTY CQ TEST              2052Z");
            Assert.NotNull(s);
            Assert.Equal(3_588_200, s!.FrequencyHz);
            Assert.Equal("OK1MSL", s.Call);
        }
    }
}
