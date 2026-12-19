// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using System.Text;
using Rtty.Decoding;
using Rtty.Native;
using Xunit;

namespace Rtty.Tests
{
    /// <summary>Senden und Empfangen über die native Engine (läuft nur, wenn rttyeng gebaut ist).</summary>
    public class EngineTests
    {
        private static bool HaveLib()
        {
            try { _ = RttyEngine.Version; return true; } catch (DllNotFoundException) { return false; }
        }

        [Fact]
        public void Afsk_roundtrip_through_decoder_A()
        {
            if (!HaveLib()) return;
            const string msg = "CQ CQ DE DA6NEL DA6NEL PSE K ";
            using var tx = new AfskTransmitter(RttyEngine.SampleRate, 2125, 2295, 45.45, 0.5, 1.5, 0.2, 1);
            tx.Put("THE QUICK BROWN FOX JUMPS OVER THE LAZY DOG " + msg + "73");
            tx.Start();
            var audio = new System.Collections.Generic.List<float>();
            var buf = new float[1024];
            var echo = new StringBuilder();
            for (int i = 0; i < 2000 && (tx.Active || i < 5); i++)
            {
                bool more = tx.Render(buf, buf.Length, true, echo);
                audio.AddRange(buf);
                if (!more && !tx.Active) break;
            }
            audio.AddRange(new float[RttyEngine.SampleRate]);
            var rnd = new Random(1);
            var x = audio.Select(s => s + (float)(rnd.NextDouble() - 0.5) * 0.05f).ToArray();

            using var e = new RttyEngine(threaded: false);
            var p = EngineParams.Default; p.DeepOn = 0;
            e.SetParams(p);
            for (int i = 0; i < x.Length; i += 512)
            {
                int n = Math.Min(512, x.Length - i);
                e.Push(x.AsSpan(i, n).ToArray(), n);
            }
            e.Flush();
            string got = new(e.Take(DecoderId.A).Select(c => c.C).ToArray());
            // die ersten Zeichen gehen beim Einrasten verloren, danach muss alles stimmen
            Assert.Contains("CQ DE DA6NEL DA6NEL PSE K 73", got);
            Assert.Contains("DA6NEL", echo.ToString());
        }
    }
}
