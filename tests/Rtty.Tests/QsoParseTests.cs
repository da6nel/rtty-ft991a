using Rtty.Decoding;
using Xunit;

namespace Rtty.Tests
{
    public class QsoParseTests
    {
        [Theory]
        [InlineData("DA6NEL 599 14 14", 1, "14")]
        [InlineData("TU DA6NEL 599 15 15 DE IZ2XCK", 1, "15")]
        [InlineData("DA6NEL 599 14 - 14", 1, "14")]
        [InlineData("DA6NEL 5NN 042 042", 1, "042")]
        [InlineData("DA6NEL 599 001 1234 001 1234", 2, "001 1234")]
        [InlineData("DA6NEL 599 NY NY", 1, "NY")]
        [InlineData("CQ TEST DE DA6NEL DA6NEL K F5GKW F5GKW", 1, null)]
        [InlineData("DA6NEL 599", 1, null)]
        public void Austausch(string text, int fields, string? expected) => Assert.Equal(expected, QsoParse.Exchange(text, "DA6NEL", fields));

        [Fact]
        public void Ragchew()
        {
            var (rst, name, qth) = QsoParse.Ragchew("R TNX FER CALL UR RST 579 579 NAME PETER QTH DRESDEN HW?");
            Assert.Equal("579", rst); Assert.Equal("PETER", name); Assert.Equal("DRESDEN", qth);
        }
    }
}
