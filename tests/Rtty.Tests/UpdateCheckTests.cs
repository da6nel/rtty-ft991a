using System;
using Rtty.Update;
using Xunit;

namespace Rtty.Tests
{
    public class UpdateCheckTests
    {
        private static string Json(string tag, string file) =>
            $@"{{""tag_name"":""{tag}"",""draft"":false,""html_url"":""https://x/seite"",""assets"":[{{""name"":""{file}"",""browser_download_url"":""https://x/datei""}}]}}";

        [Theory]
        [InlineData("1.3.0", false, false)]   // gleiche Vollversion
        [InlineData("1.3.0", true, true)]     // Testversion 1.3.0 → Vollversion 1.3.0
        [InlineData("1.2.0", false, true)]
        [InlineData("1.4.0", true, false)]    // Testversion ist schon weiter
        public void MeldetNurNeueres(string mine, bool test, bool expect) =>
            Assert.Equal(expect, UpdateCheck.Parse(Json("v1.3.0", UpdateCheck.SetupFile), Version.Parse(mine), test) != null);

        [Fact]
        public void SetupDirektSonstSeite()
        {
            Assert.Equal("https://x/datei", UpdateCheck.Parse(Json("v2.0.0", UpdateCheck.SetupFile), new Version(1, 3, 0), false)!.DownloadUrl);
            Assert.Equal("https://x/seite", UpdateCheck.Parse(Json("v2.0.0", "andere.zip"), new Version(1, 3, 0), false)!.DownloadUrl);
        }
    }
}
