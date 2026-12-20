// RTTY · FT-991A Edition · DA6NEL (aus CWKey FT-991A Edition übernommen) — Rufzeichen nachschlagen über den XML-Dienst von QRZ.com
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace Rtty.Logging
{
    /// <summary>Was QRZ.com zu einem Rufzeichen weiß (leere Felder = unbekannt).</summary>
    public sealed record QrzInfo(string Call, string Name, string Qth, string Grid, string Country, double Lat, double Lon);

    /// <summary>
    /// QRZ-XML-Dienst (https://xmldata.qrz.com/xml/current/): erst Anmeldung mit Benutzername und Passwort, die Antwort
    /// enthält einen Sitzungsschlüssel; dann Abfrage «s=Schlüssel;callsign=…». Volle Daten (Name, QTH, Locator) gibt es
    /// nur mit einem QRZ-Abo ab Stufe „XML“. Ergebnisse bleiben für die Laufzeit im Speicher.
    /// </summary>
    public sealed class QrzXml
    {
        public const string Endpoint = "https://xmldata.qrz.com/xml/current/";
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };
        private readonly ConcurrentDictionary<string, QrzInfo?> _cache = new(StringComparer.OrdinalIgnoreCase);
        private readonly SemaphoreSlim _gate = new(1, 1);
        private string _key = "";
        private string _user = "", _pass = "";
        private DateTime _blockedUntil;

        /// <summary>Letzte Fehlermeldung (Anmeldung abgelehnt, Netz …), leer wenn alles gut ging.</summary>
        public string LastError { get; private set; } = "";

        public void SetLogin(string user, string pass)
        {
            user = (user ?? "").Trim(); pass = pass ?? "";
            if (user == _user && pass == _pass) return;
            _user = user; _pass = pass; _key = ""; _blockedUntil = DateTime.MinValue;
        }

        public bool HasLogin => _user.Length > 0 && _pass.Length > 0;

        private static string Agent => $"{Rtty.Brand.Name}-{typeof(QrzXml).Assembly.GetName().Version?.ToString(3) ?? "0"}";

        /// <summary>Daten zum Rufzeichen oder null (unbekannt, keine Anmeldung, Fehler; Grund in <see cref="LastError"/>).</summary>
        public async Task<QrzInfo?> LookupAsync(string call, CancellationToken ct = default)
        {
            call = (call ?? "").Trim().ToUpperInvariant();
            if (call.Length < 3 || !HasLogin) return null;
            if (_cache.TryGetValue(call, out var hit)) return hit;
            if (DateTime.UtcNow < _blockedUntil) return null;
            await _gate.WaitAsync(ct);
            try
            {
                if (_cache.TryGetValue(call, out hit)) return hit;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (_key.Length == 0 && !await LoginAsync(ct)) return null;
                    string body = await Http.GetStringAsync($"{Endpoint}?s={Uri.EscapeDataString(_key)};callsign={Uri.EscapeDataString(call)}", ct);
                    var (info, error, keyOk) = Parse(body);
                    if (!keyOk) { _key = ""; continue; }   // Sitzung abgelaufen: neu anmelden
                    LastError = error;
                    // «Not found» merken, andere Fehler nicht
                    if (info != null || error.Contains("not found", StringComparison.OrdinalIgnoreCase)) _cache[call] = info;
                    return info;
                }
                return null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { LastError = ex.Message; return null; }
            finally { _gate.Release(); }
        }

        private async Task<bool> LoginAsync(CancellationToken ct)
        {
            string url = $"{Endpoint}?username={Uri.EscapeDataString(_user)};password={Uri.EscapeDataString(_pass)};agent={Uri.EscapeDataString(Agent)}";
            string body = await Http.GetStringAsync(url, ct);
            var (key, error) = ParseSession(body);
            if (key.Length == 0)
            {
                LastError = error.Length > 0 ? error : "QRZ: Anmeldung fehlgeschlagen";
                // abgelehnte Anmeldung nicht dauernd wiederholen
                _blockedUntil = DateTime.UtcNow.AddMinutes(10);
                return false;
            }
            _key = key;
            return true;
        }

        private static XElement? Child(XElement? e, string name) => e?.Elements().FirstOrDefault(x => x.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase));
        private static string Val(XElement? e, string name) => Child(e, name)?.Value.Trim() ?? "";

        /// <summary>Sitzungsschlüssel und Fehler aus der Antwort der Anmeldung (öffentlich für die Tests).</summary>
        public static (string key, string error) ParseSession(string xml)
        {
            try
            {
                var root = XDocument.Parse(xml).Root;
                var session = Child(root, "Session");
                return (Val(session, "Key"), Val(session, "Error"));
            }
            catch (Exception ex) { return ("", ex.Message); }
        }

        /// <summary>
        /// Antwort einer Abfrage: Daten, Fehlermeldung und ob der Sitzungsschlüssel noch gilt (öffentlich für die Tests).
        /// </summary>
        public static (QrzInfo? info, string error, bool keyOk) Parse(string xml)
        {
            try
            {
                var root = XDocument.Parse(xml).Root;
                var session = Child(root, "Session");
                string error = Val(session, "Error");
                if (error.Length == 0) error = Val(session, "Message");   // z. B. Hinweis auf fehlendes XML-Abo
                bool keyOk = Val(session, "Key").Length > 0 || !(error.Contains("Session Timeout", StringComparison.OrdinalIgnoreCase) || error.Contains("Invalid session key", StringComparison.OrdinalIgnoreCase));
                var c = Child(root, "Callsign");
                if (c == null) return (null, error, keyOk);
                string first = Val(c, "name_fmt");
                if (first.Length == 0) first = string.Join(' ', new[] { Val(c, "fname"), Val(c, "name") }.Where(x => x.Length > 0));
                string qth = Val(c, "addr2");
                double.TryParse(Val(c, "lat"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double lat);
                double.TryParse(Val(c, "lon"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double lon);
                var info = new QrzInfo(Val(c, "call").ToUpperInvariant(), first, qth, Val(c, "grid").ToUpperInvariant(), Val(c, "country"), lat, lon);
                return (info, error, keyOk);
            }
            catch (Exception ex) { return (null, ex.Message, true); }
        }

        /// <summary>Anmeldung prüfen (Knopf „Prüfen“ in ⚙ › Logbuch): ok und eine kurze Meldung mit dem Abo-Stand.</summary>
        public static async Task<(bool ok, string message)> CheckLoginAsync(string user, string password, CancellationToken ct = default)
        {
            user = (user ?? "").Trim();
            if (user.Length == 0 || string.IsNullOrEmpty(password)) return (false, "Benutzername oder Passwort fehlt");
            try
            {
                string url = $"{Endpoint}?username={Uri.EscapeDataString(user)};password={Uri.EscapeDataString(password)};agent={Uri.EscapeDataString(Agent)}";
                string body = await Http.GetStringAsync(url, ct);
                var (key, error) = ParseSession(body);
                if (key.Length == 0) return (false, error.Length > 0 ? error : "Anmeldung abgelehnt");
                var sub = System.Text.RegularExpressions.Regex.Match(body, @"<SubExp>(.*?)</SubExp>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                string exp = sub.Success ? sub.Groups[1].Value.Trim() : "";
                if (exp.Contains("non-subscriber", StringComparison.OrdinalIgnoreCase)) return (true, "Anmeldung ok, aber kein XML-Abo: nur wenige Daten");
                return (true, exp.Length > 0 ? $"Anmeldung ok · Abo bis {exp}" : "Anmeldung ok");
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { return (false, ex.Message); }
        }

        /// <summary>Vorname für den Gruß: das erste Wort des Namens in Großbuchstaben («Peter Müller» → «PETER»).</summary>
        public static string FirstName(string name)
        {
            var w = (name ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return w.Length == 0 ? "" : w[0].ToUpperInvariant();
        }
    }
}
