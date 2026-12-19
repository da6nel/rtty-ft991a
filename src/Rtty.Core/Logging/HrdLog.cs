// Aus CWKey FT-991A Edition 0.9.9 übernommen
// CWKey FT-991A Edition (DA6NEL) — Upload zu HRDLog.net
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Rtty.Logging
{
    /// <summary>
    /// Lädt ein QSO ins Online-Logbuch von HRDLog.net: HTTP-POST an robot.hrdlog.net/NewEntry.aspx mit Callsign (Logbuch),
    /// Code (Upload-Code aus dem HRDLog-Profil, nicht das Passwort), App und ADIFData (ein Record). Die Antwort ist XML;
    /// ein Fehler steht in &lt;error&gt;…&lt;/error&gt;.
    /// </summary>
    public static class HrdLog
    {
        public const string Endpoint = "https://robot.hrdlog.net/NewEntry.aspx";
        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var h = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            string ver = typeof(HrdLog).Assembly.GetName().Version?.ToString(3) ?? "0";
            h.DefaultRequestHeaders.UserAgent.ParseAdd($"{Brand.Name}/{ver}");
            return h;
        }

        /// <summary>Antwort von HRDLog auswerten (öffentlich für die Tests).</summary>
        public static (bool ok, string message) ParseAnswer(string body)
        {
            body ??= "";
            var err = Regex.Match(body, @"<error>(.*?)</error>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (err.Success)
            {
                string e = err.Groups[1].Value.Trim();
                return (false, e.Length > 0 ? (e.Length > 160 ? e[..160] : e) : Lang.T("rifiutato", "refused", "abgelehnt"));
            }
            var ins = Regex.Match(body, @"<insert>\s*(\d+)\s*</insert>", RegexOptions.IgnoreCase);
            if (ins.Success && ins.Groups[1].Value == "0") return (true, Lang.T("già presente", "already there", "schon vorhanden"));
            return (true, "OK");
        }

        public static async Task<(bool ok, string message)> UploadAsync(string call, string code, string adifRecord, CancellationToken ct = default)
        {
            call = (call ?? "").Trim().ToUpperInvariant(); code = (code ?? "").Trim();
            if (call.Length == 0 || code.Length == 0) return (false, Lang.T("manca nominativo o codice di upload", "callsign or upload code missing", "Rufzeichen oder Upload-Code fehlt"));
            using var content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("Callsign", call),
                new KeyValuePair<string, string>("Code", code),
                new KeyValuePair<string, string>("App", Brand.Name),
                new KeyValuePair<string, string>("ADIFData", adifRecord.Trim()),
            });
            using var resp = await Http.PostAsync(Endpoint, content, ct);
            string body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode) return (false, $"HTTP {(int)resp.StatusCode}");
            return ParseAnswer(body);
        }
    }
}
