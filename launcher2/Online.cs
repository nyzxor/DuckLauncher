// Duck Launcher 2.0: how many launchers are open right now (the count in the side bar), and the Discord link.
//
// While the launcher is open it keeps one WebSocket to the counter (online\ in the repository, a Cloudflare
// Worker) and only ever sends "ping", every 45 seconds. The counter counts open sockets and pushes the number at
// every change: nothing that identifies the player or the PC is sent, and nothing is kept there. Switched off in
// Avançado, the launcher does not contact the counter at all.
using System;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DuckLauncher2
{
    sealed class OnlineCounter
    {
        public const string DefaultUrl = "wss://ducklauncher.nyzxor.cc/online";
        public const string Discord = "https://discord.gg/kBSg7JMFTP";
        static readonly TimeSpan PingEvery = TimeSpan.FromSeconds(45), PongWait = TimeSpan.FromSeconds(20);
        static readonly byte[] Ping = Encoding.UTF8.GetBytes("ping");

        readonly Uri url;
        readonly object gate = new object();
        readonly Random random = new Random();
        CancellationTokenSource run;
        ClientWebSocket socket;
        bool connected;
        int failures;
        string lastError = "";

        // Launchers open now, this one included. Null: not known yet, switched off, or the counter cannot be reached.
        public int? Count { get; private set; }
        public bool Enabled { get { lock (gate) return run != null; } }
        public bool Unreachable { get; private set; }
        // Raised on a pool thread.
        public event Action Changed;

        public OnlineCounter(string url)
        {
            this.url = new Uri(string.IsNullOrWhiteSpace(url) ? DefaultUrl : url.Trim());
        }

        public void Start()
        {
            CancellationTokenSource cts;
            lock (gate)
            {
                if (run != null) return;
                run = cts = new CancellationTokenSource();
                failures = 0;
                Unreachable = false;
            }
            Task.Run(() => Loop(cts.Token));
            Raise();
        }

        public void Stop()
        {
            Shut(false);
            Raise();
        }

        // At close: a proper goodbye, so the count drops at once. Waits at most a second and a half.
        public void Close()
        {
            Shut(true);
        }

        void Shut(bool wait)
        {
            CancellationTokenSource cts;
            ClientWebSocket ws;
            lock (gate)
            {
                cts = run;
                ws = socket;
                run = null;
                Count = null;
                Unreachable = false;
            }
            if (cts == null) return;
            if (ws != null && ws.State == WebSocketState.Open)
            {
                try
                {
                    var bye = ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
                    if (wait) bye.Wait(1500);
                }
                catch { }
            }
            cts.Cancel();
        }

        async Task Loop(CancellationToken stop)
        {
            while (!stop.IsCancellationRequested)
            {
                connected = false;
                try { await Session(stop); }
                catch (Exception ex) { lastError = ex.GetBaseException().Message; }
                if (stop.IsCancellationRequested) break;

                bool down = false;
                lock (gate)
                {
                    if (connected) failures = 0;
                    failures++;
                    // one drop keeps the last number while it reconnects; a second one says the counter is out
                    if (failures == 2) down = true;
                    if (failures >= 2) { Count = null; Unreachable = true; }
                }
                if (down) Log.Write("contador online fora do ar: " + lastError);
                Raise();
                // 2, 4, 8 ... up to 60 seconds, spread so launchers do not all come back at the same instant
                double seconds = Math.Min(60, Math.Pow(2, Math.Min(failures, 6))) * (0.75 + random.NextDouble() * 0.5);
                try { await Task.Delay(TimeSpan.FromSeconds(seconds), stop); }
                catch (OperationCanceledException) { break; }
            }
        }

        // One connection, until it closes or goes quiet.
        async Task Session(CancellationToken stop)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var ws = new ClientWebSocket())
            {
                ws.Options.KeepAliveInterval = TimeSpan.Zero;   // the "ping" below does that, and proves the counter is there
                using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    limit.CancelAfter(TimeSpan.FromSeconds(15));
                    await ws.ConnectAsync(url, limit.Token);
                }
                lock (gate) { if (!stop.IsCancellationRequested) socket = ws; }
                connected = true;
                try
                {
                    var buffer = new byte[2048];
                    int filled = 0;
                    DateTime heard = DateTime.UtcNow, nextPing = DateTime.UtcNow + PingEvery;
                    Task<WebSocketReceiveResult> receive = null;
                    while (ws.State == WebSocketState.Open && !stop.IsCancellationRequested)
                    {
                        if (receive == null) receive = ws.ReceiveAsync(new ArraySegment<byte>(buffer, filled, buffer.Length - filled), stop);
                        TimeSpan wait = nextPing - DateTime.UtcNow;
                        if (wait < TimeSpan.Zero) wait = TimeSpan.Zero;
                        if (await Task.WhenAny(receive, Task.Delay(wait, stop)) == receive)
                        {
                            var r = await receive;
                            receive = null;
                            if (r.MessageType == WebSocketMessageType.Close) break;
                            filled += r.Count;
                            if (!r.EndOfMessage)
                            {
                                if (filled >= buffer.Length) break;   // not something the counter sends
                                continue;
                            }
                            string text = Encoding.UTF8.GetString(buffer, 0, filled);
                            filled = 0;
                            heard = DateTime.UtcNow;
                            var m = Regex.Match(text, "\"online\"\\s*:\\s*(\\d+)");
                            int n;
                            if (m.Success && int.TryParse(m.Groups[1].Value, out n))
                            {
                                bool back;
                                lock (gate)
                                {
                                    back = Unreachable;
                                    if (run == null) break;
                                    Count = n;
                                    Unreachable = false;
                                    failures = 0;
                                }
                                if (back) Log.Write("contador online: de volta (" + n + " online)");
                                Raise();
                            }
                        }
                        else
                        {
                            if (stop.IsCancellationRequested) break;
                            if (DateTime.UtcNow - heard > PingEvery + PongWait) { lastError = "sem resposta ao ping"; break; }
                            await ws.SendAsync(new ArraySegment<byte>(Ping), WebSocketMessageType.Text, true, stop);
                            nextPing = DateTime.UtcNow + PingEvery;
                        }
                    }
                }
                finally
                {
                    lock (gate) { if (socket == ws) socket = null; }
                }
            }
        }

        void Raise()
        {
            var h = Changed;
            if (h != null) h();
        }
    }
}
