// RTTY · FT-991A Edition · DA6NEL — Abstimmung der drei Decoder pro Zeichen (Stufe 1)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;

namespace Rtty.Decoding
{
    /// <summary>Ein Zeichen nach der Abstimmung.</summary>
    public sealed class VotedChar
    {
        public char C { get; init; }
        /// <summary>Zeit auf der Zeitachse von Decoder A (Sekunden Audio).</summary>
        public double T { get; init; }
        /// <summary>Anteil der Stimmen für das Zeichen, 0…1.</summary>
        public double Confidence { get; init; }
        /// <summary>Knapp entschieden oder nur ein unsicherer Decoder: im Text markiert, Kontextkorrektur darf prüfen.</summary>
        public bool Uncertain { get; init; }
        /// <summary>Was jeder Decoder an dieser Stelle las (A, B, C; null = nichts).</summary>
        public DecodedChar?[] Votes { get; init; } = new DecodedChar?[3];
        /// <summary>Andere Kandidaten, die Stimmen bekamen, beste zuerst.</summary>
        public string Alternatives { get; init; } = "";
        /// <summary>Ziffernreihe (für die Kontextkorrektur der Umschaltung).</summary>
        public bool Fig { get; init; }
        public byte Code { get; init; }
        /// <summary>Weiche Bits des Gewinners (aus A oder B; leer bei C allein): &gt; 0 = Mark.</summary>
        public float[] Llr { get; init; } = Array.Empty<float>();

        /// <summary>Hat Decoder <paramref name="d"/> etwas anderes gelesen (überstimmt)?</summary>
        public bool Overruled(DecoderId d) => Votes[(int)d] is { } v && v.C != C;
    }

    /// <summary>
    /// Führt die Zeichen der Decoder A, B und C zusammen. Die Zeitstempel werden zuerst ausgerichtet (Decoder C sieht
    /// die Zeichenmitte, A und B melden nach dem Stoppbit; der Versatz wird laufend gemessen), dann gruppiert: was
    /// innerhalb einer halben Zeichenlänge liegt, ist dieselbe Stelle. Pro Stelle gewinnt die gewichtete Mehrheit;
    /// das Gewicht jedes Decoders hängt von seiner Sicherheit und vom Rauschabstand ab (schwach: C zählt mehr,
    /// stark: A und B). Decoder, die gerade mitlesen, aber an der Stelle nichts melden, stimmen für „kein Zeichen“.
    /// </summary>
    public sealed class CharVoter
    {
        private readonly List<DecodedChar> _pending = new();
        private readonly List<DecodedChar>[] _hist = { new(), new(), new() };
        private readonly double[] _offset = { 0, 0, DefaultDeepOffset };
        private readonly int[] _offsetMatches = new int[3];
        private double _lastEstimate = double.NegativeInfinity;
        private double _released = double.NegativeInfinity;

        /// <summary>Startwert für den Versatz von C gegen A (Sekunden), bis er gemessen ist.</summary>
        public const double DefaultDeepOffset = -0.12;

        public double Baud { get; set; } = 45.45;
        /// <summary>Rauschabstand von Decoder A in dB (steuert die Gewichte).</summary>
        public double SnrDb { get; set; } = 10;
        /// <summary>Decoder C läuft (dann wartet die Abstimmung auf ihn).</summary>
        public bool DeepActive { get; set; }
        /// <summary>Wie weit C hinter dem Audio liegt (Sekunden).</summary>
        public double DeepLag { get; set; } = 3;

        public VoterWeights Weights { get; set; } = VoterWeights.Default;

        /// <summary>Gemessener Versatz eines Decoders gegen A (Sekunden).</summary>
        public double Offset(DecoderId d) => _offset[(int)d];
        public int OffsetMatches(DecoderId d) => _offsetMatches[(int)d];

        private double CharSeconds => 7.5 / Math.Max(20, Baud);

        /// <summary>Wie lange die Abstimmung hinter dem Audio zurückbleibt.</summary>
        /// <remarks>Solange C noch kein Fenster gelesen hat (Verzug unbekannt), wird ein ganzes Fenster gewartet.</remarks>
        public double Hold => DeepActive ? (DeepLag <= 0.01 ? 13.0 : Math.Max(0.4, DeepLag + 1.5)) : 0.4;

        public void Add(IEnumerable<DecodedChar> chars)
        {
            foreach (var c in chars)
            {
                _pending.Add(c);
                var h = _hist[(int)c.Source];
                h.Add(c);
                if (h.Count > 400) h.RemoveRange(0, h.Count - 300);
            }
        }

        public void Clear()
        {
            _pending.Clear();
            foreach (var h in _hist) h.Clear();
            _released = double.NegativeInfinity;
        }

        /// <summary>
        /// Gibt die Stellen aus, die älter als <see cref="Hold"/> sind (<paramref name="now"/> = Sekunden Audio). Mit
        /// <paramref name="final"/> alles (Ende einer Aufnahme).
        /// </summary>
        public List<VotedChar> Drain(double now, bool final = false)
        {
            if (now - _lastEstimate > 1.0 || final) { EstimateOffsets(); _lastEstimate = now; }
            var output = new List<VotedChar>();
            if (_pending.Count == 0) return output;
            double tol = 0.5 * CharSeconds;
            double release = final ? double.PositiveInfinity : now - Hold;

            var items = _pending.Select(c => (c, t: c.T - _offset[(int)c.Source])).OrderBy(x => x.t).ToList();
            var clusters = new List<List<(DecodedChar c, double t)>>();
            foreach (var it in items)
            {
                List<(DecodedChar c, double t)>? best = null;
                double bestD = double.MaxValue;
                for (int k = clusters.Count - 1; k >= 0 && k >= clusters.Count - 4; k--)
                {
                    var cl = clusters[k];
                    if (cl.Any(m => m.c.Source == it.c.Source)) continue;
                    double centre = cl.Average(m => m.t);
                    double d = Math.Abs(it.t - centre);
                    if (d <= tol && d < bestD) { best = cl; bestD = d; }
                }
                if (best != null) best.Add(it); else clusters.Add(new List<(DecodedChar, double)> { it });
            }

            var used = new HashSet<DecodedChar>();
            foreach (var cl in clusters)
            {
                double centre = cl.Average(m => m.t);
                if (centre > release - tol) break;
                foreach (var m in cl) used.Add(m.c);
                if (centre <= _released) continue;          // zu spät gekommen: Stelle ist schon ausgegeben
                var v = Vote(cl, centre);
                if (v != null) output.Add(v);
                _released = Math.Max(_released, centre - tol);
            }
            _pending.RemoveAll(used.Contains);
            // was weit hinter der Ausgabe liegt, kommt nicht mehr dran
            _pending.RemoveAll(c => c.T - _offset[(int)c.Source] < _released - 5);
            return output;
        }

        private static double total0(Dictionary<char, double> score, double none) => score.Values.Sum() + none;

        /// <summary>Hat Decoder <paramref name="d"/> um die Zeit <paramref name="t"/> (Zeitachse A) gerade mitgelesen?</summary>
        private bool Tracking(DecoderId d, double t)
        {
            var h = _hist[(int)d];
            double off = _offset[(int)d];
            double span = 12 * CharSeconds;
            int before = 0, after = 0;
            for (int i = h.Count - 1; i >= 0; i--)
            {
                double ti = h[i].T - off;
                if (ti < t - span) break;
                if (ti <= t + span) { if (ti < t) before++; else after++; }
            }
            return before > 0 || after > 0;
        }

        private VotedChar? Vote(List<(DecodedChar c, double t)> cl, double centre)
        {
            var w = Weights.For(SnrDb);
            var score = new Dictionary<char, double>();
            var votes = new DecodedChar?[3];
            foreach (var (c, _) in cl)
            {
                votes[(int)c.Source] = c;
                double s = w[(int)c.Source] * (Weights.ConfFloor + (1 - Weights.ConfFloor) * c.Confidence);
                score[c.C] = score.GetValueOrDefault(c.C) + s;
            }
            double none = 0;
            for (int d = 0; d < 3; d++)
            {
                if (votes[d] != null) continue;
                if (d == 2 && !DeepActive) continue;
                if (Tracking((DecoderId)d, centre)) none += w[d] * (d == 2 ? Weights.AbsentC : Weights.Absent);
            }
            // C läuft: das Netz ist das Rückgrat (auf der Testbank mit Abstand am besten); A und B korrigieren es nur,
            // wenn sie sich einig und sicher sind und C selbst unsicher ist, und fügen nur dann ein Zeichen ein.
            if (DeepActive && Weights.Backbone)
            {
                var a = votes[0]; var b = votes[1]; var c = votes[2];
                bool abAgree = a != null && b != null && a.C == b.C;
                DecodedChar? pick = null;
                bool overridden = false;
                if (c != null)
                {
                    if (abAgree && a!.C != c.C && Math.Min(a.Conf, b!.Conf) >= Weights.OverrideConf && c.Conf < Weights.KeepConf) { pick = a; overridden = true; }
                    else pick = c;
                }
                else if (!Tracking(DecoderId.C, centre))
                {
                    pick = abAgree ? a : (a != null && (b == null || a.Conf >= b.Conf) ? a : b);
                }
                else if (abAgree && Math.Min(a!.Conf, b!.Conf) >= Weights.InsertConf) pick = a;
                if (pick == null) return null;
                double sh = total0(score, none) is var tt && tt > 0 ? score.GetValueOrDefault(pick.C) / tt : 0;
                bool unsure = overridden || pick.Conf < Weights.SingleConf || (c != null && ((a != null && a.C != c.C) || (b != null && b.C != c.C)) && pick.Conf < 230);
                var src = cl.Select(m => m.c).Where(x => x.C == pick.C && x.Source != DecoderId.C).OrderByDescending(x => x.Conf).FirstOrDefault();
                return new VotedChar
                {
                    C = pick.C, T = centre, Confidence = sh, Uncertain = unsure && !Ita2.ShiftFree(pick.C), Votes = votes,
                    Alternatives = new string(score.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).Where(k => k != pick.C).ToArray()),
                    Fig = pick.Fig, Code = pick.Code, Llr = src?.Llr ?? Array.Empty<float>(),
                };
            }
            var ranked = score.OrderByDescending(kv => kv.Value).ToList();
            var (ch, best) = (ranked[0].Key, ranked[0].Value);
            double total = score.Values.Sum() + none;
            if (none > best) return null;
            var winner = cl.Select(m => m.c).Where(c => c.C == ch).OrderByDescending(c => c.Source == DecoderId.C ? 0 : 1).ThenByDescending(c => c.Conf).First();
            var llrSrc = cl.Select(m => m.c).Where(c => c.C == ch && c.Source != DecoderId.C).OrderByDescending(c => c.Conf).FirstOrDefault();
            double share = total > 0 ? best / total : 0;
            bool single = cl.Count == 1;
            bool uncertain = share < Weights.UncertainShare || (single && winner.Conf < Weights.SingleConf);
            return new VotedChar
            {
                C = ch,
                T = centre,
                Confidence = share,
                Uncertain = uncertain && !Ita2.ShiftFree(ch),
                Votes = votes,
                Alternatives = new string(ranked.Skip(1).Select(kv => kv.Key).ToArray()),
                Fig = winner.Fig,
                Code = winner.Code,
                Llr = llrSrc?.Llr ?? Array.Empty<float>(),
            };
        }

        /// <summary>
        /// Versatz von B und C gegen A messen: der Versatz, bei dem die meisten gleichen Zeichen zusammenfallen
        /// (Suche von −2,5 s bis +1 s in 10-ms-Schritten).
        /// </summary>
        private void EstimateOffsets()
        {
            for (int s = 1; s <= 2; s++)
            {
                var src = _hist[s].Where(c => !Ita2.ShiftFree(c.C)).TakeLast(120).ToList();
                // Bezug: A, sonst (bei C) B
                var refList = _hist[0].Where(c => !Ita2.ShiftFree(c.C)).ToList();
                double refOff = 0;
                if (refList.Count < 10 && s == 2) { refList = _hist[1].Where(c => !Ita2.ShiftFree(c.C)).ToList(); refOff = _offset[1]; }
                if (src.Count < 10 || refList.Count < 10) continue;
                var refT = refList.Select(c => (t: c.T - refOff, c.C)).OrderBy(x => x.t).ToArray();
                var times = refT.Select(x => x.t).ToArray();
                int bestN = -1; double bestD = _offset[s];
                double tolM = 0.25 * CharSeconds;
                for (int k = -250; k <= 100; k++)
                {
                    double d = k * 0.01;
                    int n = 0;
                    foreach (var c in src)
                    {
                        double t = c.T - d;
                        int i = Array.BinarySearch(times, t - tolM);
                        if (i < 0) i = ~i;
                        for (; i < times.Length && times[i] <= t + tolM; i++)
                            if (refT[i].C == c.C) { n++; break; }
                    }
                    // bei Gleichstand den Wert nahe am bisherigen nehmen
                    if (n > bestN || (n == bestN && Math.Abs(d - _offset[s]) < Math.Abs(bestD - _offset[s]))) { bestN = n; bestD = d; }
                }
                if (bestN >= 8 && bestN >= 0.3 * src.Count)
                {
                    _offset[s] = _offsetMatches[s] == 0 ? bestD : 0.7 * _offset[s] + 0.3 * bestD;
                    _offsetMatches[s] = bestN;
                }
            }
        }
    }

    /// <summary>Gewichte der Abstimmung (mit der Testbank eingestellt).</summary>
    public sealed record VoterWeights
    {
        /// <summary>Gewichte A, B, C bei schwachem Signal (Rauschabstand unter <see cref="WeakDb"/>).</summary>
        public double[] Weak { get; init; } = { 1.0, 0.8, 1.6 };
        /// <summary>Gewichte A, B, C bei starkem Signal (über <see cref="StrongDb"/>); dazwischen linear.</summary>
        public double[] Strong { get; init; } = { 1.2, 1.0, 0.9 };
        public double WeakDb { get; init; } = 4;
        public double StrongDb { get; init; } = 16;
        /// <summary>Sicherheit 0 zählt noch so viel (Anteil der vollen Stimme).</summary>
        public double ConfFloor { get; init; } = 0.3;
        /// <summary>Ein mitlesender Decoder ohne Zeichen an der Stelle zählt so viel für „kein Zeichen“.</summary>
        public double Absent { get; init; } = 0.6;
        /// <summary>Dasselbe für Decoder C (das Netz lässt selten Zeichen aus, sein Schweigen zählt mehr).</summary>
        public double AbsentC { get; init; } = 1.0;
        /// <summary>Unter diesem Stimmenanteil gilt das Zeichen als unsicher.</summary>
        public double UncertainShare { get; init; } = 0.6;
        /// <summary>Hat nur ein Decoder gelesen, gilt es unter dieser Sicherheit (0…255) als unsicher.</summary>
        public int SingleConf { get; init; } = 140;

        /// <summary>Läuft C, ist es das Rückgrat (sonst gewichtete Mehrheit wie ohne C).</summary>
        public bool Backbone { get; init; } = true;
        /// <summary>A und B überstimmen C nur, wenn beide mindestens so sicher sind (0…255) …</summary>
        public int OverrideConf { get; init; } = 240;
        /// <summary>… und C unter dieser Sicherheit liegt.</summary>
        public int KeepConf { get; init; } = 200;
        /// <summary>Schweigt C an einer Stelle, fügen A und B nur gemeinsam und ab dieser Sicherheit ein Zeichen ein.</summary>
        public int InsertConf { get; init; } = 256;

        public static VoterWeights Default { get; } = new();

        public double[] For(double snrDb)
        {
            double a = Math.Clamp((snrDb - WeakDb) / Math.Max(1, StrongDb - WeakDb), 0, 1);
            var w = new double[3];
            for (int i = 0; i < 3; i++) w[i] = Weak[i] + a * (Strong[i] - Weak[i]);
            return w;
        }
    }
}
