// RTTY · FT-991A Edition · DA6NEL — Testbank: Aufnahmen durch die Decoder, Zeichenfehlerrate vorher/nachher
// Bewertung wie IonoTTY tools/score.py (CER über den Text mit zusammengefassten Leerzeichen).
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Rtty.Decoding;
using Rtty.Dsp;
using Rtty.Native;

namespace Rtty.Bench
{
    /// <summary>Ergebnis einer Aufnahme: der Text jedes Decoders, der Abstimmung und der Korrektur.</summary>
    public sealed class BenchResult
    {
        public string Name { get; init; } = "";
        public string Reference { get; init; } = "";
        public Dictionary<string, string> Copy { get; } = new();
        public Dictionary<string, double> Cer { get; } = new();
        public double OffsetB { get; set; }
        public double OffsetC { get; set; }
    }

    public static class TestBench
    {
        public static readonly string[] Columns = { "A", "B", "C", "Abst.", "Korr." };
        private static readonly Lazy<Rtty.Data.CtyDat> Cty = new(() => Rtty.Data.CtyDat.Load());

        /// <summary>manifest.csv der IonoTTY-Testaufnahmen: Datei → (Mark, Space, Baud, umgekehrt).</summary>
        public static Dictionary<string, (double mark, double space, double baud, bool rev)> Manifest(string dir)
        {
            var m = new Dictionary<string, (double, double, double, bool)>(StringComparer.OrdinalIgnoreCase);
            string f = Path.Combine(dir, "manifest.csv");
            if (!File.Exists(f)) return m;
            var lines = File.ReadAllLines(f);
            var head = lines[0].Split(',');
            int iF = Array.IndexOf(head, "file"), iB = Array.IndexOf(head, "baud"), iM = Array.IndexOf(head, "mark_hz"),
                iS = Array.IndexOf(head, "space_hz"), iP = Array.IndexOf(head, "polarity");
            foreach (var l in lines.Skip(1))
            {
                var p = l.Split(',');
                if (p.Length <= Math.Max(iF, iS) || iF < 0) continue;
                double D(int i, double d) => i >= 0 && double.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;
                m[p[iF]] = (D(iM, 2125), D(iS, 2295), D(iB, 45.45), iP >= 0 && p[iP].Trim() == "reversed");
            }
            return m;
        }

        public static BenchResult Run(string wav, double mark, double space, double baud, bool rev, bool deep = true, VoterWeights? weights = null)
        {
            var (x, rate) = WavFile.ReadMono(wav);
            if (rate != RttyEngine.SampleRate) x = new StreamResampler(rate, RttyEngine.SampleRate).Process(x, x.Length);
            using var eng = new RttyEngine(threaded: false);
            var p = EngineParams.Default;
            p.Mark = mark; p.Space = space; p.Baud = baud; p.Rev = rev ? 1 : 0; p.DeepOn = deep ? 1 : 0;
            eng.SetParams(p);
            var voter = new CharVoter { Baud = baud, Weights = weights ?? VoterWeights.Default };
            var raw = new[] { new StringBuilder(), new StringBuilder(), new StringBuilder() };
            var voted = new List<VotedChar>();
            const int block = 1024;
            var buf = new float[block];
            for (int i = 0; i < x.Length; i += block)
            {
                int n = Math.Min(block, x.Length - i);
                Array.Copy(x, i, buf, 0, n);
                eng.Push(buf, n);
                eng.RunDeep();
                Collect(eng, voter, raw);
                var st = eng.Status();
                voter.SnrDb = st.SnrDb;
                voter.DeepActive = st.DeepState == 1;
                voter.DeepLag = st.DeepLag;
                voted.AddRange(voter.Drain(st.Time));
            }
            eng.Flush();
            Collect(eng, voter, raw);
            voted.AddRange(voter.Drain(eng.Status().Time, final: true));

            string reference = File.Exists(Path.ChangeExtension(wav, ".txt")) ? File.ReadAllText(Path.ChangeExtension(wav, ".txt")) : "";
            var r = new BenchResult { Name = Path.GetFileNameWithoutExtension(wav), Reference = reference, OffsetB = voter.Offset(DecoderId.B), OffsetC = voter.Offset(DecoderId.C) };
            r.Copy["A"] = raw[0].ToString();
            r.Copy["B"] = raw[1].ToString();
            r.Copy["C"] = raw[2].ToString();
            r.Copy["Abst."] = new string(voted.Select(v => v.C).ToArray());
            var fixer = new ContextCorrector { Cty = Cty.Value };
            r.Copy["Korr."] = fixer.CorrectAll(voted);
            foreach (var (k, v) in r.Copy) r.Cer[k] = reference.Length > 0 ? Score.Cer(reference, v) : double.NaN;
            return r;
        }

        private static void Collect(RttyEngine eng, CharVoter voter, StringBuilder[] raw)
        {
            for (int d = 0; d < 3; d++)
            {
                var list = eng.Take((DecoderId)d);
                foreach (var c in list) raw[d].Append(c.C);
                voter.Add(list);
            }
        }
    }

    /// <summary>Zeichenfehlerrate wie IonoTTY tools/score.py.</summary>
    public static class Score
    {
        public static string Norm(string s) =>
            string.Join(' ', (s ?? "").ToUpperInvariant().Replace('\r', ' ').Replace('\n', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));

        public static int Edit(string a, string b)
        {
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                    cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                (prev, cur) = (cur, prev);
            }
            return prev[b.Length];
        }

        public static double Cer(string reference, string copy)
        {
            string r = Norm(reference), c = Norm(copy);
            return r.Length == 0 ? 0 : (double)Edit(r, c) / r.Length;
        }
    }
}
