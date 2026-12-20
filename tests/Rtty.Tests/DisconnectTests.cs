// SPDX-License-Identifier: GPL-3.0-or-later
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Rtty.Rig;
using Xunit;

namespace Rtty.Tests
{
    /// <summary>„Trennen“ muss die Verbindung als getrennt melden (bis 1.0.3 blieb der Knopf auf „Trennen“).</summary>
    public class DisconnectTests
    {
        [Fact]
        public void Cat_dispose_reports_disconnected()
        {
            var r = new Ft991Cat("COM_TEST");
            r.OnAnswer("FA014085000");
            Assert.Equal(14_085_000, r.FreqA);
            r.Dispose();
            Assert.False(r.Connected);
            Assert.False(r.Ready);
            Assert.Equal(0, r.FreqA);
        }

        [Fact]
        public void Rigctld_dispose_reports_disconnected()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int port = ((IPEndPoint)l.LocalEndpoint).Port;
            var r = new RigctldRig("127.0.0.1", port);
            r.Start();
            using var c = l.AcceptTcpClient();
            for (int i = 0; i < 50 && !r.Connected; i++) Thread.Sleep(20);
            Assert.True(r.Connected);
            r.Dispose();
            Assert.False(r.Connected);
            l.Stop();
        }

        [Fact]
        public void Audio_dispose_reports_disconnected()
        {
            var r = new AudioOnlyRig();
            r.Start();
            Assert.True(r.Connected);
            r.Dispose();
            Assert.False(r.Connected);
        }
    }
}
