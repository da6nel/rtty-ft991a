// Aus CWKey FT-991A Edition übernommen (HF-Sun-SDR) — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

using Rtty;

namespace Rtty.Data
{
    /// <summary>Un paese DXCC di cty.dat.</summary>
    public sealed record CtyEntity(string Name, string Prefix, string Continent, int CqZone, int ItuZone, double Lat = 0, double Lon = 0);

    /// <summary>Risultato del controllo di un nominativo.</summary>
    public sealed record CtyResult(string Call, bool Valid, CtyEntity? Entity, string Reason);

    /// <summary>
    /// Elenco dei prefissi DXCC nel formato cty.dat di AD1C (country-files.com), lo stesso di N1MM+, Log4OM,
    /// WSJT-X e JTDX. Una copia è dentro il programma; un cty.dat accanto all'eseguibile o in
    /// Documenti › SunKey ha la precedenza (così si aggiorna senza ricompilare).
    /// </summary>
    public sealed class CtyDat
    {
        private readonly Dictionary<string, CtyEntity> _prefix = new(StringComparer.Ordinal);
        private readonly Dictionary<string, CtyEntity> _exact = new(StringComparer.Ordinal);
        private int _maxPrefix;

        public string Source { get; private set; } = "";
        public int EntityCount { get; private set; }
        /// <summary>Versione (es. VER20250115), se il file la indica.</summary>
        public string Version { get; private set; } = "";

        // forma di un nominativo: prefisso di 1-3 caratteri, una cifra, poi lettere e cifre che finiscono con una lettera
        private static readonly Regex Shape = new(@"^(?=[A-Z0-9]*[A-Z])[A-Z0-9]{1,3}[0-9][A-Z0-9]{0,3}[A-Z]$", RegexOptions.Compiled);
        private static readonly HashSet<string> Suffixes = new(StringComparer.Ordinal) { "P", "M", "MM", "AM", "QRP", "A", "R", "B", "LH", "J", "N", "QRPP" };

        public static CtyDat Parse(TextReader r, string source = "")
        {
            var c = new CtyDat { Source = source };
            var sb = new StringBuilder();
            CtyEntity? cur = null;
            string? line;
            while ((line = r.ReadLine()) != null)
            {
                if (line.Length == 0) continue;
                if (!char.IsWhiteSpace(line[0]))
                {
                    // intestazione: nome: CQ: ITU: continente: lat: lon: fuso: prefisso:
                    var f = line.Split(':');
                    if (f.Length < 8) continue;
                    int.TryParse(f[1].Trim(), out int cq);
                    int.TryParse(f[2].Trim(), out int itu);
                    // in cty.dat ist die Länge nach Westen positiv: umdrehen (Osten positiv)
                    double.TryParse(f[4].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double lat);
                    double.TryParse(f[5].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double lonW);
                    cur = new CtyEntity(f[0].Trim(), f[7].Trim().TrimStart('*'), f[3].Trim(), cq, itu, lat, -lonW);
                    c.EntityCount++;
                    sb.Clear();
                    continue;
                }
                if (cur == null) continue;
                sb.Append(line.Trim());
                if (!line.TrimEnd().EndsWith(';')) continue;
                foreach (var raw in sb.ToString().TrimEnd(';').Split(','))
                {
                    string p = Clean(raw);
                    if (p.Length == 0) continue;
                    var ent = Override(raw, cur);   // Sonderangaben (CQ-Zone) [ITU-Zone] {Kontinent} dieses Präfixes
                    if (p[0] == '=')
                    {
                        string call = p[1..];
                        if (call.StartsWith("VER", StringComparison.Ordinal) && call.Length == 11 && cur.Name.Length > 0 && c.Version == "") c.Version = call;
                        if (call == "VERSION") continue;
                        c._exact[call] = ent;
                    }
                    else
                    {
                        c._prefix.TryAdd(p, ent);
                        c._maxPrefix = Math.Max(c._maxPrefix, p.Length);
                    }
                }
                sb.Clear();
            }
            if (c.Version == "")
                foreach (var k in c._exact.Keys)
                    if (k.StartsWith("VER2", StringComparison.Ordinal) && k.Length == 11) { c.Version = k; break; }
            return c;
        }

        /// <summary>Toglie le correzioni di zona e continente: (cq) [itu] &lt;lat/lon&gt; {cont} ~fuso~.</summary>
        /// <summary>Korrekturen eines Präfixes in der cty.dat: (CQ-Zone), [ITU-Zone], {Kontinent}; ohne Korrektur das Land unverändert. Aus CWK PRO 1.4.</summary>
        private static CtyEntity Override(string raw, CtyEntity e)
        {
            static string? Inside(string s, char open, char close)
            {
                int a = s.IndexOf(open);
                if (a < 0) return null;
                int b = s.IndexOf(close, a + 1);
                return b > a ? s.Substring(a + 1, b - a - 1).Trim() : null;
            }
            var r = e;
            if (Inside(raw, '(', ')') is { } cq && int.TryParse(cq, out int z) && z > 0) r = r with { CqZone = z };
            if (Inside(raw, '[', ']') is { } itu && int.TryParse(itu, out int iz) && iz > 0) r = r with { ItuZone = iz };
            if (Inside(raw, '{', '}') is { } cont && cont.Length == 2) r = r with { Continent = cont.ToUpperInvariant() };
            return r;
        }

        private static string Clean(string s)
        {
            var sb = new StringBuilder(s.Length);
            char close = '\0';
            foreach (char ch in s.Trim())
            {
                if (close != '\0') { if (ch == close) close = '\0'; continue; }
                close = ch switch { '(' => ')', '[' => ']', '<' => '>', '{' => '}', '~' => '~', _ => '\0' };
                if (close == '\0') sb.Append(ch);
            }
            return sb.ToString().Trim().ToUpperInvariant();
        }

        /// <summary>Paese di un nominativo (anche con /P, /MM, EA8/…), null se nessun prefisso corrisponde.</summary>
        public CtyEntity? Lookup(string call)
        {
            call = call.Trim().ToUpperInvariant();
            if (_exact.TryGetValue(call, out var e)) return e;
            string key = PrefixPart(call);
            for (int n = Math.Min(_maxPrefix, key.Length); n > 0; n--)
                if (_prefix.TryGetValue(key[..n], out e)) return e;
            return null;
        }

        /// <summary>Parte del nominativo che decide il paese: EA8/IK0ABC → EA8; IK0ABC/P → IK0ABC.</summary>
        private static string PrefixPart(string call)
        {
            var parts = call.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1) return call;
            var keep = new List<string>();
            foreach (var p in parts) if (!Suffixes.Contains(p) && !(p.Length == 1 && char.IsDigit(p[0]))) keep.Add(p);
            if (keep.Count == 0) return parts[0];
            if (keep.Count == 1) return keep[0];
            // due parti: quella più corta è il prefisso del paese (EA8/IK0ABC, IK0ABC/EA8)
            return keep[0].Length <= keep[1].Length ? keep[0] : keep[1];
        }

        /// <summary>Il nominativo che resta togliendo prefissi e suffissi aggiunti (per controllarne la forma).</summary>
        private static string BaseCall(string call)
        {
            string best = "";
            foreach (var p in call.Split('/', StringSplitOptions.RemoveEmptyEntries)) if (p.Length > best.Length) best = p;
            return best;
        }

        /// <summary>Un nominativo è valido se ha la forma di un nominativo e un prefisso DXCC noto.</summary>
        public CtyResult Check(string text)
        {
            string call = (text ?? "").Trim().Trim('.', ',', ';', ':', '?', '!').ToUpperInvariant();
            if (call.Length == 0) return new CtyResult(call, false, null, Lang.T("testo vuoto", "empty text", "leerer Text"));
            if (_exact.TryGetValue(call, out var ex)) return new CtyResult(call, true, ex, "");
            if (!Regex.IsMatch(call, @"^[A-Z0-9/]+$")) return new CtyResult(call, false, null, Lang.T("caratteri non ammessi", "characters not allowed", "unzulässige Zeichen"));
            if (call.Split('/').Length > 3) return new CtyResult(call, false, null, Lang.T("troppe barre", "too many slashes", "zu viele Schrägstriche"));
            if (!Shape.IsMatch(BaseCall(call))) return new CtyResult(call, false, null, Lang.T("non ha la forma di un nominativo", "not shaped like a callsign", "sieht nicht wie ein Rufzeichen aus"));
            var e = Lookup(call);
            return e == null ? new CtyResult(call, false, null, Lang.T("prefisso sconosciuto", "unknown prefix", "unbekanntes Präfix")) : new CtyResult(call, true, e, "");
        }

        /// <summary>
        /// Lädt cty.dat: angegebener Pfad, neben dem Programm, im Einstellungsordner, sonst die eingebaute Kopie.
        /// </summary>
        public static CtyDat Load(string? path = null)
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            foreach (var p in new[] { path ?? "", Path.Combine(AppContext.BaseDirectory, "cty.dat"), Path.Combine(Settings.AppSettings.Folder, "cty.dat") })
            {
                if (p.Length == 0 || !File.Exists(p)) continue;
                try { using var r = new StreamReader(p, Encoding.Latin1); var c = Parse(r, p); if (c.EntityCount > 100) return c; }
                catch { }
            }
            using var s = typeof(CtyDat).Assembly.GetManifestResourceStream("Cty.cty.dat")
                ?? throw new FileNotFoundException("cty.dat interno mancante");
            using var rr = new StreamReader(s, Encoding.Latin1);
            return Parse(rr, "interno");
        }
    }
}
