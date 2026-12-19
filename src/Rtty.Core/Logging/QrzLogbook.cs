// Aus CWKey FT-991A Edition 0.9.9 übernommen
// HF-Sun-SDR — decodificatore e keyer CW per SunSDR2 DX via TCI
// Copyright (C) 2026 IZ0JNY
// QRZ.com-Logbuch (Logbook-API), 2026
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Rtty.Logging
{
    /// <summary>
    /// Lädt QSOs ins QRZ.com-Logbuch (https://logbook.qrz.com/api): HTTP-POST mit KEY, ACTION=INSERT und ADIF=…,
    /// Antwort als «RESULT=OK&amp;LOGID=…» oder «RESULT=FAIL&amp;REASON=…». Der Schlüssel steht im QRZ-Logbuch unter
    /// Settings; die API setzt beim Besitzer des Logbuchs ein QRZ-Abo ab Stufe „XML“ voraus.
    /// </summary>
    public static class QrzLogbook
    {
        public const string Endpoint = "https://logbook.qrz.com/api";

        /// <summary>Grund von QRZ.com kurz und verständlich.</summary>
        public static string QrzReason(string reason)
        {
            string r = (reason ?? "").ToLowerInvariant();
            if (r.Contains("duplicate")) return Lang.T("doppione", "duplicate", "Duplikat");
            if (r.Contains("invalid api key") || r.Contains("access denied") || r.Contains("auth")) return Lang.T("chiave API non valida", "invalid API key", "API-Schlüssel ungültig");
            if (r.Contains("subscription")) return Lang.T("serve un abbonamento QRZ", "QRZ subscription needed", "QRZ-Abo nötig");
            return reason ?? "";
        }
        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            var h = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            // QRZ verlangt eine erkennbare Kennung des Programms
            string ver = typeof(QrzLogbook).Assembly.GetName().Version?.ToString(3) ?? "0";
            h.DefaultRequestHeaders.UserAgent.ParseAdd($"{Brand.Name}/{ver}");
            return h;
        }

        /// <summary>Zerlegt «A=1&amp;B=2» (Werte URL-kodiert).</summary>
        public static Dictionary<string, string> ParseAnswer(string body)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var part in (body ?? "").Trim().Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int i = part.IndexOf('=');
                string k = i < 0 ? part : part.Substring(0, i);
                string v = i < 0 ? "" : part.Substring(i + 1);
                try { v = Uri.UnescapeDataString(v.Replace('+', ' ')); } catch { }
                d[k.Trim()] = v.Trim();
            }
            return d;
        }

        /// <summary>
        /// Ein QSO (ADIF-Record mit &lt;EOR&gt;) ins Logbuch. Zurück: ob es geklappt hat und eine kurze Meldung
        /// (LOGID oder Grund). Ein Duplikat meldet QRZ als Fehler mit Grund „duplicate“.
        /// </summary>
        public static async Task<(bool ok, string message)> InsertAsync(string apiKey, string adifRecord, CancellationToken ct = default) =>
            await InsertAsync(apiKey, adifRecord, false, ct);

        /// <summary>Wie oben; <paramref name="replace"/> ersetzt ein gleiches QSO (OPTION=REPLACE) statt es als Duplikat abzulehnen.</summary>
        public static async Task<(bool ok, string message)> InsertAsync(string apiKey, string adifRecord, bool replace, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(apiKey)) return (false, Lang.T("manca la chiave API", "API key missing", "API-Schlüssel fehlt"));
            var form = new List<KeyValuePair<string, string>>
            {
                new("KEY", apiKey.Trim()),
                new("ACTION", "INSERT"),
                new("ADIF", adifRecord.Trim()),
            };
            if (replace) form.Add(new("OPTION", "REPLACE"));
            using var content = new FormUrlEncodedContent(form);
            using var resp = await Http.PostAsync(Endpoint, content, ct);
            string body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode) return (false, $"HTTP {(int)resp.StatusCode}");
            var a = ParseAnswer(body);
            a.TryGetValue("RESULT", out string? result);
            if (string.Equals(result, "OK", StringComparison.OrdinalIgnoreCase) || string.Equals(result, "REPLACE", StringComparison.OrdinalIgnoreCase))
                return (true, a.TryGetValue("LOGID", out var id) ? "LOGID " + id : "OK");
            string reason = a.TryGetValue("REASON", out var r) && r.Length > 0 ? r : body.Trim();
            if (reason.Length > 160) reason = reason.Substring(0, 160);
            return (false, reason);
        }

        /// <summary>Ein QSO über seine LOGID löschen (ACTION=DELETE).</summary>
        public static async Task<(bool ok, string message)> DeleteAsync(string apiKey, string logId, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(apiKey)) return (false, Lang.T("manca la chiave API", "API key missing", "API-Schlüssel fehlt"));
            if (string.IsNullOrWhiteSpace(logId)) return (false, "LOGID?");
            using var content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("KEY", apiKey.Trim()),
                new KeyValuePair<string, string>("ACTION", "DELETE"),
                new KeyValuePair<string, string>("LOGIDS", logId.Trim()),
            });
            using var resp = await Http.PostAsync(Endpoint, content, ct);
            string body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode) return (false, $"HTTP {(int)resp.StatusCode}");
            var a = ParseAnswer(body);
            a.TryGetValue("RESULT", out string? result);
            if (string.Equals(result, "OK", StringComparison.OrdinalIgnoreCase)) return (true, "OK");
            string reason = a.TryGetValue("REASON", out var r) && r.Length > 0 ? r : body.Trim();
            return (false, reason.Length > 160 ? reason[..160] : reason);
        }
    }
}
