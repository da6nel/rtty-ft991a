// RTTY · FT-991A Edition · DA6NEL — DX-Cluster-Client, aus CWKey FT-991A Edition 0.9.9 übernommen
// (ursprünglich HF-Sun-SDR, Copyright (C) 2026 IZ0JNY)
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Rtty.Spots
{
    /// <summary>Uno spot del DX cluster.</summary>
    public sealed record ClusterSpot(long FrequencyHz, string Call, string Spotter, string Comment, DateTime Utc);

    /// <summary>Bekannte DX-Cluster für die Auswahl in ⚙ › Logbuch.</summary>
    public sealed record ClusterPreset(string Title, string Host, int Port, string Command)
    {
        /// <summary>DX Spider: RTTY-Skimmer-Spots (RBN) sind dort ab Werk aus und kommen erst nach diesem Befehl.</summary>
        private const string RttySkimmer = "set/skimmer rtty";
        public static readonly ClusterPreset Default = new("G6NHU-2 (England)", "dxspider.co.uk", 7300, RttySkimmer);
        public static readonly ClusterPreset Log4Om = new("Log4OM auf diesem PC", "127.0.0.1", 7373, "");
        public static readonly ClusterPreset[] All = { Default, new("DA0BCC-7 (München)", "dx.da0bcc.de", 7300, RttySkimmer), Log4Om };

        public static ClusterPreset? Find(string host, int port) =>
            All.FirstOrDefault(p => p.Port == port && string.Equals(p.Host, (host ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>Antwortet unter der Adresse etwas?</summary>
        public static async Task<bool> AnswersAsync(string host, int port, int timeoutMs = 2000)
        {
            try
            {
                using var tcp = new TcpClient();
                using var t = new CancellationTokenSource(timeoutMs);
                await tcp.ConnectAsync(host, port, t.Token);
                return true;
            }
            catch { return false; }
        }
    }

    /// <summary>
    /// Cliente telnet di un DX cluster: il server cluster interno di Log4OM (che rimanda gli spot che riceve) o
    /// un qualunque cluster DX Spider/AR-Cluster/CC Cluster. Fa il login con il nominativo, legge le righe
    /// «DX de …» e tiene gli spot degli ultimi minuti. Si ricollega da solo se la connessione cade.
    /// </summary>
    public sealed class ClusterClient : IDisposable
    {
        private static readonly Regex Line = new(
            @"^DX de\s+(?<spotter>[A-Z0-9/#\-]+):?\s+(?<freq>\d+(?:\.\d+)?)\s+(?<call>[A-Z0-9/]+)\s+(?<comment>.*?)\s*(?<time>\d{4})Z",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly object _lock = new();
        private readonly Dictionary<string, ClusterSpot> _spots = new(StringComparer.OrdinalIgnoreCase);
        private CancellationTokenSource? _cts;

        public string Host { get; }
        public int Port { get; }
        public string Login { get; }
        /// <summary>Befehl einige Sekunden nach der Anmeldung (leer = keiner).</summary>
        public string Command { get; }
        /// <summary>Per quanto tempo uno spot resta valido.</summary>
        public TimeSpan MaxAge { get; set; } = TimeSpan.FromMinutes(20);
        public bool Connected { get; private set; }
        public string Status { get; private set; } = "";
        public event Action<ClusterSpot>? SpotReceived;

        /// <summary>Wartezeit auf die Frage nach dem Rufzeichen und danach vor dem Befehl (Tests verkürzen sie).</summary>
        internal TimeSpan StepWait = TimeSpan.FromSeconds(3);

        public ClusterClient(string host, int port, string login, string command = "")
        {
            Host = host; Port = port; Login = login; Command = command;
        }

        /// <summary>Riconosce una riga «DX de …» (frequenza in kHz).</summary>
        public static ClusterSpot? Parse(string line, DateTime? now = null)
        {
            var m = Line.Match(line.Trim());
            if (!m.Success) return null;
            if (!double.TryParse(m.Groups["freq"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double khz)) return null;
            if (khz < 1000 || khz > 1_000_000) return null;
            return new ClusterSpot((long)Math.Round(khz * 1000), m.Groups["call"].Value.ToUpperInvariant(),
                m.Groups["spotter"].Value.ToUpperInvariant(), m.Groups["comment"].Value.Trim(), now ?? DateTime.UtcNow);
        }

        /// <summary>Aggiunge uno spot (l'ultimo per ogni nominativo vince).</summary>
        public void Add(ClusterSpot s)
        {
            lock (_lock) _spots[s.Call] = s;
            try { SpotReceived?.Invoke(s); } catch { }
        }

        /// <summary>Spot ancora validi tra <paramref name="loHz"/> e <paramref name="hiHz"/>.</summary>
        public List<ClusterSpot> Spots(long loHz, long hiHz)
        {
            var limit = DateTime.UtcNow - MaxAge;
            lock (_lock)
            {
                foreach (var k in _spots.Where(p => p.Value.Utc < limit).Select(p => p.Key).ToList()) _spots.Remove(k);
                return _spots.Values.Where(s => s.FrequencyHz >= loHz && s.FrequencyHz <= hiHz).OrderBy(s => s.FrequencyHz).ToList();
            }
        }

        public void Start()
        {
            _cts?.Cancel();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _ = Task.Run(() => Loop(ct));
        }

        private async Task Loop(CancellationToken ct)
        {
            // öffentliche Cluster nicht im Sekundentakt anrufen: nach Fehlern oder sofortigem Abwurf die Pause verdoppeln (10 s … 5 min)
            var pause = TimeSpan.FromSeconds(5);
            while (!ct.IsCancellationRequested)
            {
                var since = DateTime.UtcNow;
                try
                {
                    using var tcp = new TcpClient();
                    Status = $"verbinde mit {Host}:{Port} …";
                    using (var t = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        t.CancelAfter(TimeSpan.FromSeconds(8));
                        await tcp.ConnectAsync(Host, Port, t.Token);
                    }
                    Connected = true;
                    Status = $"verbunden mit {Host}:{Port}";
                    using var stream = tcp.GetStream();
                    var buf = new byte[4096];
                    var sb = new StringBuilder();
                    // 0 = Rufzeichen steht noch aus (nach StepWait auch ohne Frage senden), 1 = Befehl steht noch aus, 2 = fertig
                    int step = 0;
                    var due = DateTime.UtcNow + StepWait;
                    Task<int>? readTask = null;
                    async Task Login1() { await SendLine(stream, Login.Trim().ToUpperInvariant(), ct); step = Command.Length > 0 ? 1 : 2; due = DateTime.UtcNow + StepWait; }
                    while (!ct.IsCancellationRequested)
                    {
                        readTask ??= stream.ReadAsync(buf, ct).AsTask();
                        if (step < 2)
                        {
                            var left = due - DateTime.UtcNow;
                            if (left > TimeSpan.Zero) await Task.WhenAny(readTask, Task.Delay(left, ct));
                            if (DateTime.UtcNow >= due)
                            {
                                if (step == 0) await Login1();
                                else { await SendLine(stream, Command, ct); step = 2; }
                            }
                            if (!readTask.IsCompleted) continue;
                        }
                        int n = await readTask;
                        readTask = null;
                        if (n <= 0) break;
                        sb.Append(Encoding.Latin1.GetString(buf, 0, n));
                        string text = sb.ToString();
                        if (step == 0 && Regex.IsMatch(text, @"(login|call|callsign|nominativo)\s*:?\s*$", RegexOptions.IgnoreCase))
                        {
                            await Login1(); sb.Clear(); continue;
                        }
                        int nl;
                        while ((nl = text.IndexOf('\n')) >= 0)
                        {
                            string line = text[..nl].TrimEnd('\r');
                            text = text[(nl + 1)..];
                            if (Parse(line) is { } s) Add(s);
                        }
                        sb.Clear().Append(text);
                    }
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex) { Status = $"{Host}:{Port} nicht erreichbar ({ex.Message})"; }
                Connected = false;
                pause = DateTime.UtcNow - since > TimeSpan.FromMinutes(2) ? TimeSpan.FromSeconds(10) : TimeSpan.FromSeconds(Math.Min(300, pause.TotalSeconds * 2));
                try { await Task.Delay(pause, ct); } catch { break; }
            }
            Connected = false;
        }

        private static async Task SendLine(NetworkStream s, string line, CancellationToken ct)
        {
            if (line.Length == 0) return;
            await s.WriteAsync(Encoding.ASCII.GetBytes(line + "\r\n"), ct);
        }

        public void Dispose()
        {
            _cts?.Cancel();
        }
    }
}
