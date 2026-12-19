using Rtty.Settings;
using Xunit;

public class SettingsJsonTests
{
    [Fact]
    public void RoundTrip()
    {
        var s = new AppSettings { MyCall = "DA6NEL", ClusterPort = 7300 };
        var r = AppSettings.FromJson(s.ToJson());
        Assert.Equal("DA6NEL", r.MyCall);
        Assert.Equal(7300, r.ClusterPort);
        Assert.Equal(s.Macros.Count, r.Macros.Count);
    }

    [Fact]
    public void Garbage_Throws()
    {
        Assert.ThrowsAny<System.Exception>(() => AppSettings.FromJson("kein json"));
    }
}
