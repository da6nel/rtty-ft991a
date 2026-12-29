using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Rtty.Settings;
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

        /// <summary>Kleiner Cluster am eigenen Rechner: Anmeldung (mit und ohne Frage), dann der Befehl, dann Spots.</summary>
        [Theory]
        [InlineData("login: ")]
        [InlineData("")]
        public async Task AnmeldenBefehlSpot(string prompt)
        {
            var srv = new TcpListener(IPAddress.Loopback, 0);
            srv.Start();
            try
            {
                int port = ((IPEndPoint)srv.LocalEndpoint).Port;
                var got = new TaskCompletionSource<ClusterSpot>();
                using var c = new ClusterClient("127.0.0.1", port, "n0call", "set/skimmer rtty") { StepWait = TimeSpan.FromMilliseconds(200) };
                c.SpotReceived += s => got.TrySetResult(s);
                c.Start();
                using var peer = await srv.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5));
                using var rd = new StreamReader(peer.GetStream());
                using var wr = new StreamWriter(peer.GetStream()) { AutoFlush = true };
                if (prompt.Length > 0) await wr.WriteAsync(prompt);
                Assert.Equal("N0CALL", await rd.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)));
                await wr.WriteAsync("Hello\r\nN0CALL de TEST >\r\n");
                Assert.Equal("set/skimmer rtty", await rd.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(5)));
                await wr.WriteAsync("DX de DL8LAS-#:   14082.9  S51W    RTTY        17 dB 45 BPS CQ     1234Z 14\r\n");
                Assert.Equal("S51W", (await got.Task.WaitAsync(TimeSpan.FromSeconds(5))).Call);
            }
            finally { srv.Stop(); }
        }

        [Fact]
        public void Voreinstellung()
        {
            Assert.Equal("set/skimmer rtty", ClusterPreset.Find("DXSpider.co.uk", 7300)!.Command);
            Assert.Equal("", ClusterPreset.Find("127.0.0.1", 7373)!.Command);
            Assert.Null(ClusterPreset.Find("cluster.example", 7300));
            // gespeicherte Adresse aus 1.2.0 bleibt beim Laden stehen; umgestellt wird erst nach der Prüfung
            var s = AppSettings.FromJson("{\"ClusterHost\":\"127.0.0.1\",\"ClusterPort\":7373}");
            Assert.Equal("127.0.0.1", s.ClusterHost);
            Assert.False(s.ClusterLocalChecked);
        }
    }
}
