// RTTY · FT-991A Edition · DA6NEL — Kommandozeile: Testbank und Dekodieren von Aufnahmen
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Rtty.Bench;
using Rtty.Native;

namespace Rtty.Cli
{
    public static class Program
    {
        public static int Main(string[] args)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            if (args.Length >= 2 && args[0] == "bench") return Bench(args[1], !args.Contains("--no-deep"), args.Contains("--verbose"));
            if (args.Length >= 2 && args[0] == "decode") return Decode(args);
            Console.WriteLine("rtty-cli bench <Ordner mit WAV + TXT + manifest.csv> [--no-deep] [--verbose]");
            Console.WriteLine("rtty-cli decode <datei.wav> [mark] [space] [baud]");
            Console.WriteLine(RttyEngine.Version);
            return 1;
        }

        private static int Bench(string dir, bool deep, bool verbose)
        {
            var man = TestBench.Manifest(dir);
            var files = Directory.GetFiles(dir, "*.wav").OrderBy(f => f).ToList();
            Console.WriteLine($"{RttyEngine.Version}");
            Console.WriteLine($"{"Aufnahme",-40}" + string.Concat(TestBench.Columns.Select(c => $"{c,8}")) + "   Versatz B/C");
            var sum = TestBench.Columns.ToDictionary(c => c, _ => 0.0);
            int n = 0;
            foreach (var f in files)
            {
                var (mark, space, baud, rev) = man.TryGetValue(Path.GetFileName(f), out var m) ? m : (2125.0, 2295.0, 45.45, false);
                var r = TestBench.Run(f, mark, space, baud, rev, deep);
                Console.WriteLine($"{r.Name,-40}" + string.Concat(TestBench.Columns.Select(c => $"{r.Cer[c] * 100,7:0.0}%")) + $"   {r.OffsetB:+0.00;-0.00}/{r.OffsetC:+0.00;-0.00}");
                if (verbose)
                    foreach (var c in TestBench.Columns) Console.WriteLine($"    {c,-6} {Score.Norm(r.Copy[c])}");
                foreach (var c in TestBench.Columns) sum[c] += r.Cer[c];
                n++;
            }
            if (n > 0) Console.WriteLine($"{"Mittel",-40}" + string.Concat(TestBench.Columns.Select(c => $"{sum[c] / n * 100,7:0.0}%")));
            return 0;
        }

        private static int Decode(string[] args)
        {
            double D(int i, double d) => args.Length > i && double.TryParse(args[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;
            var r = TestBench.Run(args[1], D(2, 2125), D(3, 2295), D(4, 45.45), false);
            foreach (var c in TestBench.Columns) Console.WriteLine($"{c,-6} {Score.Norm(r.Copy[c])}");
            return 0;
        }
    }
}
