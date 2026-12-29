// RTTY · FT-991A Edition · DA6NEL — Hinweis auf neue Vollversionen (GitHub-Releases), nach CWKey FT-991A Edition 0.9.12
// (ursprünglich HF-Sun-SDR, Copyright (C) 2026 IZ0JNY)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Rtty.Update
{
    /// <summary>Eine neuere Version auf GitHub. <paramref name="FileName"/> leer = kein Setup dabei, der Link führt zur Seite.</summary>
    public sealed record UpdateInfo(Version Version, string Tag, string DownloadUrl, string PageUrl, string FileName);

    /// <summary>
    /// Fragt GitHub nach der neuesten Vollversion („latest“ enthält nie Testversionen). Gesendet wird nur die Anfrage selbst.
    /// </summary>
    public static class UpdateCheck
    {
        public const string Repo = "da6nel/rtty-ft991a";
        public const string LatestApi = "https://api.github.com/repos/" + Repo + "/releases/latest";
        public const string ReleasesPage = "https://github.com/" + Repo + "/releases/latest";
        public const string SetupFile = "RTTY-FT991A-Setup.exe";

        /// <summary>Version aus „v1.3.0“ oder „v1.3.0-test“; null, wenn nicht lesbar.</summary>
        public static Version? ParseTag(string? tag)
        {
            string s = (tag ?? "").Trim().TrimStart('v', 'V');
            int dash = s.IndexOfAny(new[] { '-', '+' });
            if (dash >= 0) s = s[..dash];
            return Version.TryParse(s, out var v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null;
        }

        /// <summary>Antwort von „releases/latest“. Eine Testversion bekommt auch die Vollversion mit derselben Nummer gemeldet.</summary>
        public static UpdateInfo? Parse(string json, Version current, bool currentIsTest)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True) return null;
            string tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
            var v = ParseTag(tag);
            var cur = new Version(current.Major, current.Minor, Math.Max(0, current.Build));
            if (v == null || v < cur || (v == cur && !currentIsTest)) return null;
            string page = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? ReleasesPage : ReleasesPage;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                foreach (var a in assets.EnumerateArray())
                    if (a.TryGetProperty("name", out var n) && string.Equals(n.GetString(), SetupFile, StringComparison.OrdinalIgnoreCase)
                        && a.TryGetProperty("browser_download_url", out var u) && u.GetString() is { } url)
                        return new UpdateInfo(v, tag, url, page, SetupFile);
            return new UpdateInfo(v, tag, page, page, "");
        }

        public static async Task<UpdateInfo?> CheckAsync(Version current, bool currentIsTest, CancellationToken ct = default)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"RTTY-FT991A/{current.ToString(3)}");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return Parse(await http.GetStringAsync(LatestApi, ct), current, currentIsTest);
        }
    }
}
