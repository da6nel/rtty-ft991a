// RTTY · FT-991A Edition · DA6NEL — CQ-Automatik, unverändert aus CWKey FT-991A Edition 0.9.9 (HfSunSdr.Morse.CqRepeat)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace Rtty.Tx
{
    /// <summary>
    /// CQ-Automatik: ein Makro (meist F1, CQ) wird wiederholt gesendet, mit einer Hörpause dazwischen,
    /// bis eine Obergrenze erreicht ist, jemand antwortet oder der Bediener eingreift.
    /// <para>
    /// Der Baustein kennt weder Oberfläche noch Sprache noch Funkgerät. Das Programm verbindet ihn an drei Stellen:
    /// <see cref="SendRequested"/> → Makro senden; <see cref="TxFinished"/> ← der Ruf ist zu Ende gesendet;
    /// <see cref="Tick"/> ← regelmäßig (z. B. alle 100 ms). Dekodierter Text aus der Pause kommt über <see cref="Heard"/>.
    /// </para>
    /// <para>
    /// CQ automatic repeat (proposed for CWK PRO as well): a self-contained state machine, independent of UI,
    /// language and radio. Wire <see cref="SendRequested"/>, <see cref="TxFinished"/>, <see cref="Tick"/> and <see cref="Heard"/>.
    /// </para>
    /// </summary>
    public sealed class CqRepeat
    {
        public enum Phase { Off, Sending, Waiting }

        /// <summary>Warum die Automatik aufgehört hat.</summary>
        public enum StopReason
        {
            /// <summary>Esc, Stopp-Knopf oder ↻ erneut gedrückt.</summary>
            User,
            /// <summary>Höchstzahl an Rufen erreicht.</summary>
            MaxCalls,
            /// <summary>Höchstdauer erreicht.</summary>
            MaxTime,
            /// <summary>In der Pause wurde eine Antwort dekodiert.</summary>
            Answer,
            /// <summary>Im Sendefeld wurde getippt.</summary>
            Typing,
            /// <summary>Ein anderes Makro wurde gesendet.</summary>
            OtherMacro,
            /// <summary>Ein QSO wurde geloggt.</summary>
            Logged,
            /// <summary>Die Frequenz wurde verstellt (Mausrad, VFO am Funkgerät).</summary>
            Tuned,
            /// <summary>Das Band wurde gewechselt.</summary>
            BandChanged,
            /// <summary>SWR über der Grenze, Senden abgebrochen.</summary>
            Swr,
            /// <summary>Senden nicht möglich (keine Verbindung zum Funkgerät o. Ä.).</summary>
            TxFailed,
        }

        /// <summary>Hörpause zwischen dem Ende eines Rufs und dem Beginn des nächsten.</summary>
        public TimeSpan Pause { get; set; } = TimeSpan.FromSeconds(5);
        /// <summary>Höchstens so viele Rufe (1 … 99).</summary>
        public int MaxCalls { get; set; } = 10;
        /// <summary>Höchstens so lange ab dem ersten Ruf.</summary>
        public TimeSpan MaxTime { get; set; } = TimeSpan.FromMinutes(10);
        /// <summary>In der Pause aufhören, sobald eine Antwort dekodiert wird.</summary>
        public bool StopOnAnswer { get; set; } = true;
        /// <summary>Text unmittelbar nach dem Senden nicht als Antwort werten (Nachlauf des Decoders).</summary>
        public TimeSpan Settle { get; set; } = TimeSpan.FromMilliseconds(700);

        public Phase Current { get; private set; } = Phase.Off;
        public bool Active => Current != Phase.Off;
        /// <summary>Nummer des laufenden bzw. letzten Rufs (1 = erster).</summary>
        public int Calls { get; private set; }
        public DateTime StartedUtc { get; private set; }
        /// <summary>Rufzeichen der erkannten Antwort (nach <see cref="StopReason.Answer"/>), sonst leer.</summary>
        public string AnswerCall { get; private set; } = "";
        public StopReason? LastStop { get; private set; }

        private DateTime _pauseStart, _pauseEnd;

        /// <summary>Jetzt den Ruf senden (Makro auslösen).</summary>
        public event Action? SendRequested;
        /// <summary>Die Automatik hat aufgehört.</summary>
        public event Action<StopReason>? Stopped;
        /// <summary>Zustand geändert (für die Anzeige).</summary>
        public event Action? Changed;

        /// <summary>Automatik starten: der erste Ruf geht sofort hinaus.</summary>
        public void Start(DateTime nowUtc)
        {
            Current = Phase.Sending;
            Calls = 1;
            StartedUtc = nowUtc;
            AnswerCall = "";
            LastStop = null;
            Changed?.Invoke();
            SendRequested?.Invoke();
        }

        /// <summary>Der Ruf ist zu Ende gesendet: Pause beginnt (oder Ende, wenn die Grenze erreicht ist).</summary>
        public void TxFinished(DateTime nowUtc)
        {
            if (Current != Phase.Sending) return;
            if (Calls >= Math.Clamp(MaxCalls, 1, 99)) { Stop(StopReason.MaxCalls); return; }
            if (nowUtc - StartedUtc >= MaxTime) { Stop(StopReason.MaxTime); return; }
            Current = Phase.Waiting;
            _pauseStart = nowUtc;
            _pauseEnd = nowUtc + Pause;
            Changed?.Invoke();
        }

        /// <summary>Regelmäßig aufrufen: nach der Pause den nächsten Ruf auslösen.</summary>
        public void Tick(DateTime nowUtc)
        {
            if (Current != Phase.Waiting || nowUtc < _pauseEnd) return;
            if (nowUtc - StartedUtc >= MaxTime) { Stop(StopReason.MaxTime); return; }
            Calls++;
            Current = Phase.Sending;
            Changed?.Invoke();
            SendRequested?.Invoke();
        }

        /// <summary>
        /// Dekodierter Text seit dem Ende des Rufs. <paramref name="answerCall"/> liefert das Rufzeichen einer Antwort
        /// oder null (das Programm entscheidet, was als Rufzeichen gilt, z. B. mit cty.dat und ohne das eigene).
        /// </summary>
        public void Heard(string textSinceTxEnd, DateTime nowUtc, Func<string, string?> answerCall)
        {
            if (!StopOnAnswer || Current != Phase.Waiting || nowUtc - _pauseStart < Settle) return;
            if (string.IsNullOrWhiteSpace(textSinceTxEnd)) return;
            if (answerCall(textSinceTxEnd) is { Length: > 2 } call)
            {
                AnswerCall = call;
                Stop(StopReason.Answer);
            }
        }

        /// <summary>Automatik beenden (ohne Wirkung, wenn sie nicht läuft).</summary>
        public void Stop(StopReason reason)
        {
            if (Current == Phase.Off) return;
            Current = Phase.Off;
            LastStop = reason;
            Changed?.Invoke();
            Stopped?.Invoke(reason);
        }

        /// <summary>Restzeit der Pause (0 außerhalb der Pause).</summary>
        public TimeSpan PauseLeft(DateTime nowUtc) => Current == Phase.Waiting && _pauseEnd > nowUtc ? _pauseEnd - nowUtc : TimeSpan.Zero;

        /// <summary>Fortschritt der Pause 0 … 1 (für den Balken).</summary>
        public double PauseProgress(DateTime nowUtc)
        {
            if (Current != Phase.Waiting) return 0;
            double total = (_pauseEnd - _pauseStart).TotalMilliseconds;
            return total <= 0 ? 1 : Math.Clamp((nowUtc - _pauseStart).TotalMilliseconds / total, 0, 1);
        }

        /// <summary>Wie viele Rufe nach dem laufenden noch erlaubt sind.</summary>
        public int CallsLeft => Math.Max(0, Math.Clamp(MaxCalls, 1, 99) - Calls);

        /// <summary>Verbleibende Zeit bis zur Höchstdauer.</summary>
        public TimeSpan TimeLeft(DateTime nowUtc) => Active && StartedUtc + MaxTime > nowUtc ? StartedUtc + MaxTime - nowUtc : TimeSpan.Zero;
    }
}
