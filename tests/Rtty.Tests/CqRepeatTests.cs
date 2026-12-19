using System;
using System.Collections.Generic;
using Rtty.Tx;
using Xunit;

namespace Rtty.Tests
{
    /// <summary>0.9.3: CQ-Automatik – Ruf, Pause, nächster Ruf, Obergrenzen, Antwort, Stopp.</summary>
    public class CqRepeatTests
    {
        private static readonly DateTime T0 = new(2026, 12, 12, 19, 0, 0, DateTimeKind.Utc);

        private static (CqRepeat cq, List<string> log) Make(int maxCalls = 10, double pauseS = 5, double maxMin = 10)
        {
            var cq = new CqRepeat { MaxCalls = maxCalls, Pause = TimeSpan.FromSeconds(pauseS), MaxTime = TimeSpan.FromMinutes(maxMin) };
            var log = new List<string>();
            cq.SendRequested += () => log.Add("send");
            cq.Stopped += r => log.Add("stop:" + r);
            return (cq, log);
        }

        [Fact]
        public void ErsterRufSofortDannPauseDannNaechster()
        {
            var (cq, log) = Make();
            cq.Start(T0);
            Assert.Equal(new[] { "send" }, log);
            Assert.Equal(CqRepeat.Phase.Sending, cq.Current);
            cq.Tick(T0.AddSeconds(30));                 // während des Sendens passiert nichts
            Assert.Single(log);
            cq.TxFinished(T0.AddSeconds(10));           // Ruf fertig: Pause bis 15 s
            Assert.Equal(CqRepeat.Phase.Waiting, cq.Current);
            cq.Tick(T0.AddSeconds(14));
            Assert.Single(log);
            Assert.Equal(0.8, cq.PauseProgress(T0.AddSeconds(14)), 3);
            Assert.Equal(TimeSpan.FromSeconds(1), cq.PauseLeft(T0.AddSeconds(14)));
            cq.Tick(T0.AddSeconds(15));
            Assert.Equal(new[] { "send", "send" }, log);
            Assert.Equal(2, cq.Calls);
            Assert.Equal(CqRepeat.Phase.Sending, cq.Current);
        }

        [Fact]
        public void HoechstzahlRufe()
        {
            var (cq, log) = Make(maxCalls: 2);
            cq.Start(T0);
            cq.TxFinished(T0.AddSeconds(10));
            cq.Tick(T0.AddSeconds(15));
            cq.TxFinished(T0.AddSeconds(25));           // zweiter Ruf fertig = Grenze
            Assert.Equal(new[] { "send", "send", "stop:MaxCalls" }, log);
            Assert.False(cq.Active);
        }

        [Fact]
        public void HoechstdauerAuchInDerPause()
        {
            var (cq, log) = Make(pauseS: 30, maxMin: 1);
            cq.Start(T0);
            cq.TxFinished(T0.AddSeconds(40));
            cq.Tick(T0.AddSeconds(70));                 // Pause vorbei, aber 1 min überschritten
            Assert.Equal(new[] { "send", "stop:MaxTime" }, log);
        }

        [Fact]
        public void AntwortInDerPauseStoppt()
        {
            var (cq, log) = Make();
            cq.Start(T0);
            cq.TxFinished(T0.AddSeconds(10));
            string? Find(string t) => t.Contains("DL1ABC") ? "DL1ABC" : null;
            cq.Heard("DL1ABC", T0.AddSeconds(10.3), Find);   // zu früh: Nachlauf des Decoders
            Assert.True(cq.Active);
            cq.Heard("E E", T0.AddSeconds(11), Find);         // kein Rufzeichen
            Assert.True(cq.Active);
            cq.Heard("DL1ABC DL1ABC", T0.AddSeconds(12), Find);
            Assert.False(cq.Active);
            Assert.Equal("DL1ABC", cq.AnswerCall);
            Assert.Equal(new[] { "send", "stop:Answer" }, log);
        }

        [Fact]
        public void AntwortIgnoriertWennAbgeschaltet()
        {
            var (cq, _) = Make();
            cq.StopOnAnswer = false;
            cq.Start(T0);
            cq.TxFinished(T0.AddSeconds(10));
            cq.Heard("DL1ABC", T0.AddSeconds(12), _ => "DL1ABC");
            Assert.True(cq.Active);
        }

        [Fact]
        public void StoppVomBedienerUndZweimalStoppHarmlos()
        {
            var (cq, log) = Make();
            cq.Start(T0);
            cq.Stop(CqRepeat.StopReason.Typing);
            cq.Stop(CqRepeat.StopReason.User);
            cq.TxFinished(T0.AddSeconds(10));
            cq.Tick(T0.AddSeconds(60));
            Assert.Equal(new[] { "send", "stop:Typing" }, log);
            Assert.Equal(CqRepeat.StopReason.Typing, cq.LastStop);
        }

        [Fact]
        public void RestRufeUndRestzeit()
        {
            var (cq, _) = Make(maxCalls: 10, maxMin: 10);
            cq.Start(T0);
            Assert.Equal(9, cq.CallsLeft);
            Assert.Equal(TimeSpan.FromMinutes(8), cq.TimeLeft(T0.AddMinutes(2)));
        }
    }
}
