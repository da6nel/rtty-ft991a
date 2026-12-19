// SPDX-License-Identifier: GPL-3.0-or-later
using Rtty.Decoding;
using Xunit;

namespace Rtty.Tests
{
    public class Ita2Tests
    {
        [Theory]
        [InlineData('A', 0x03, false)]
        [InlineData('E', 0x01, false)]
        [InlineData('T', 0x10, false)]
        [InlineData('5', 0x10, true)]
        [InlineData('3', 0x01, true)]
        public void Encode_matches_ITA2(char c, int code, bool fig)
        {
            var (k, f) = Ita2.Encode(c);
            Assert.Equal(code, k);
            Assert.Equal(fig, f);
        }

        [Fact]
        public void Roundtrip_all_letters_and_digits()
        {
            foreach (char c in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789/?.-")
            {
                var (k, f) = Ita2.Encode(c);
                Assert.Equal(c, Ita2.Decode(k, f));
            }
        }

        [Fact]
        public void Qwerty_row_is_digits_in_figs()
        {
            const string row = "QWERTYUIOP";
            for (int i = 0; i < row.Length; i++)
            {
                var (k, _) = Ita2.Encode(row[i]);
                Assert.Equal("1234567890"[i], Ita2.Decode(k, true));
            }
        }
    }
}
