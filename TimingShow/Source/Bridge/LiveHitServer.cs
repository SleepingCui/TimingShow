using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace TimingShow.Bridge
{
    public static class LiveHitServer
    {
        public const int ProtocolVersion = 1;
        public const int DefaultPort = 17832;
        public const string DefaultAddress = "127.0.0.1";
        public const int DefaultHeartbeatSec = 5;
        public const int MinHeartbeatSec = 1;
        public const int MaxHeartbeatSec = 30;
        public const int DefaultRingCapacity = 8192;
        public const int MinRingCapacity = 256;
        public const int MaxRingCapacity = 65536;
        public const int DefaultQueueCapacity = 16384;
        public const int MinQueueCapacity = 256;
        public const int MaxQueueCapacity = 131072;

        private const int MaxHeaderBytes = 16384;
        private const int RequestTimeoutMs = 10000;
        private const string AnalyzerOrigin = "https://sleepingcui.github.io";
        private const string ContentType = "application/x-ndjson; charset=utf-8";

        private sealed class Entry
        {
            public long Seq;
            public byte[] Line;
        }

        private sealed class Client
        {
            public TcpClient Tcp;
            public BlockingCollection<byte[]> Queue;
            public volatile bool Closed;
        }

        private static readonly object Sync = new object();
        private static readonly List<Client> Clients = new List<Client>();
        private static readonly LinkedList<Entry> Ring = new LinkedList<Entry>();

        private static TcpListener _listener;
        private static volatile bool _running;
        private static int _port;
        private static int _requestedPort;
        private static string _address = DefaultAddress;
        private static string _host = DefaultAddress;
        private static int _ringCapacity = DefaultRingCapacity;
        private static int _queueCapacity = DefaultQueueCapacity;
        private static int _heartbeatMs = DefaultHeartbeatSec * 1000;
        private static long _seq;
        private static long _session;
        private static long _headerSeq;
        private static long _sessionHits;
        private static bool _sessionEnded;
        private static bool _sessionAngle;
        private static string _headerLine;
        private static string _sessionSong;
        private static string _lastError;

        public struct Status
        {
            public bool Running;
            public string Host;
            public int Port;
            public int Clients;
            public bool HasSession;
            public bool SessionEnded;
            public string SongName;
            public long Hits;
            public long Session;
            public string LastError;
        }

        public static bool IsRunning
        {
            get { return _running; }
        }

        public static int Port
        {
            get { return _port; }
        }

        public static Status GetStatus()
        {
            Status status = new Status();
            lock (Sync)
            {
                status.Running = _running;
                status.Host = _host;
                status.Port = _port;
                status.Clients = Clients.Count;
                status.HasSession = _headerLine != null;
                status.SessionEnded = _sessionEnded;
                status.SongName = _sessionSong;
                status.Hits = _sessionHits;
                status.Session = _session;
                status.LastError = _lastError;
            }
            return status;
        }

        public static void ApplySettings()
        {
            Settings settings = ModContext.Settings;
            if (settings == null || !settings.LiveServerEnabled)
            {
                Stop();
                return;
            }
            Start();
        }

        public static void Start()
        {
            Settings settings = ModContext.Settings;
            string address = settings == null ? DefaultAddress : settings.LiveServerAddress;
            if (string.IsNullOrWhiteSpace(address)) address = DefaultAddress;
            address = address.Trim();
            int requestedPort = settings == null ? DefaultPort : settings.LiveServerPort;
            if (requestedPort < 0 || requestedPort > 65535) requestedPort = DefaultPort;
            _heartbeatMs = ClampInt(settings == null ? DefaultHeartbeatSec : settings.LiveServerHeartbeatSec, MinHeartbeatSec, MaxHeartbeatSec) * 1000;
            _ringCapacity = ClampInt(settings == null ? DefaultRingCapacity : settings.LiveServerRingCapacity, MinRingCapacity, MaxRingCapacity);
            _queueCapacity = ClampInt(settings == null ? DefaultQueueCapacity : settings.LiveServerQueueCapacity, MinQueueCapacity, MaxQueueCapacity);

            lock (Sync)
            {
                if (_running && _requestedPort == requestedPort && string.Equals(_address, address, StringComparison.Ordinal)) return;
            }
            Stop();

            IPAddress ip;
            if (!TryParseAddress(address, out ip))
            {
                ModContext.Logger?.Error($"Live server: invalid listen address \"{address}\"");
                lock (Sync)
                {
                    _lastError = "invalid address: " + address;
                }
                return;
            }

            // A busy port falls forward to the next few numbers so one stale
            // listener (or a second game window) does not disable the feature.
            TcpListener listener = null;
            string lastError = null;
            int attempts = requestedPort == 0 ? 1 : 10;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                int candidate = requestedPort == 0 ? 0 : requestedPort + attempt;
                if (candidate > 65535) break;
                try
                {
                    listener = new TcpListener(ip, candidate);
                    listener.Start();
                    break;
                }
                catch (SocketException ex)
                {
                    listener = null;
                    lastError = ex.Message;
                }
            }

            if (listener == null)
            {
                ModContext.Logger?.Error($"Live server: cannot listen on {address}:{requestedPort} ({lastError})");
                lock (Sync)
                {
                    _lastError = lastError;
                }
                return;
            }

            int boundPort = ((IPEndPoint)listener.LocalEndpoint).Port;
            string host = DisplayHost(ip);
            lock (Sync)
            {
                _listener = listener;
                _address = address;
                _host = host;
                _requestedPort = requestedPort;
                _port = boundPort;
                _seq = 0;
                _session = 0;
                _headerSeq = 0;
                _sessionHits = 0;
                _sessionEnded = false;
                _headerLine = null;
                _sessionSong = null;
                _lastError = null;
                _running = true;
                Ring.Clear();
                Clients.Clear();
            }

            var acceptThread = new Thread(() => AcceptLoop(listener))
            {
                IsBackground = true,
                Name = "TimingShow.LiveHitServer"
            };
            acceptThread.Start();
            ModContext.Logger?.Log($"Live server listening on http://{host}:{boundPort}/live");
        }

        public static void Stop()
        {
            TcpListener listener;
            List<Client> clients = null;
            lock (Sync)
            {
                if (!_running && _listener == null) return;
                _running = false;
                listener = _listener;
                _listener = null;
                if (Clients.Count > 0)
                {
                    clients = new List<Client>(Clients);
                    Clients.Clear();
                }
                Ring.Clear();
                _seq = 0;
                _session = 0;
                _headerSeq = 0;
                _sessionHits = 0;
                _sessionEnded = false;
                _headerLine = null;
                _sessionSong = null;
                _lastError = null;
            }

            if (listener != null)
            {
                try { listener.Stop(); }
                catch { }
            }

            if (clients != null)
            {
                for (int i = 0; i < clients.Count; i++)
                {
                    CloseClient(clients[i]);
                }
            }
        }

        public static void BeginSession(string levelPath, string songName, double bpm, double speed, double pitch, bool isAngle, int difficulty, int playerCount)
        {
            if (!_running) return;
            lock (Sync)
            {
                if (!_running) return;
                _session++;
                _sessionHits = 0;
                _sessionEnded = false;
                _sessionAngle = isAngle;
                _sessionSong = songName;
                _headerSeq = ++_seq;
                _headerLine = BuildHeaderLine(_headerSeq, levelPath, songName, bpm, speed, pitch, isAngle, difficulty, playerCount < 1 ? 1 : playerCount);
                Ring.Clear();
                PublishLocked(_headerSeq, Encode(_headerLine));
            }
        }

        public static void PublishHit(int playerId, double timing, double angle, int rawMarginCode, int judgeCode, bool isXP, int floorId, double tbpm, double cbpm, double speed, double pitch, float marginScale)
        {
            if (!_running) return;
            lock (Sync)
            {
                if (!_running || _headerLine == null || _sessionEnded) return;
                int precision = 4;
                Settings settings = ModContext.Settings;
                if (settings != null) precision = Math.Max(0, settings.PercLog);
                long seq = ++_seq;
                _sessionHits++;
                PublishLocked(seq, Encode(BuildHitLine(seq, playerId, timing, angle, rawMarginCode, judgeCode, isXP, floorId, tbpm, cbpm, speed, pitch, marginScale, precision)));
            }
        }

        public static void EndSession(string reason)
        {
            if (!_running) return;
            lock (Sync)
            {
                if (!_running || _headerLine == null || _sessionEnded) return;
                _sessionEnded = true;
                long seq = ++_seq;
                string line = "{\"t\":\"end\",\"seq\":" + seq + ",\"session\":" + _session + ",\"reason\":\"" + Escape(reason) + "\",\"hits\":" + _sessionHits + "}";
                PublishLocked(seq, Encode(line));
            }
        }

        private static void PublishLocked(long seq, byte[] line)
        {
            Ring.AddLast(new Entry { Seq = seq, Line = line });
            while (Ring.Count > _ringCapacity) Ring.RemoveFirst();

            for (int i = Clients.Count - 1; i >= 0; i--)
            {
                Client client = Clients[i];
                if (client.Closed || !client.Queue.TryAdd(line))
                {
                    client.Closed = true;
                    Clients.RemoveAt(i);
                    try { client.Tcp.Close(); }
                    catch { }
                }
            }
        }

        private static void AcceptLoop(TcpListener listener)
        {
            while (_running)
            {
                TcpClient client;
                try
                {
                    client = listener.AcceptTcpClient();
                }
                catch
                {
                    break;
                }
                ThreadPool.QueueUserWorkItem(HandleClient, client);
            }
        }

        private static void HandleClient(object state)
        {
            var tcp = (TcpClient)state;
            bool handedOff = false;
            try
            {
                tcp.NoDelay = true;
                NetworkStream stream = tcp.GetStream();
                stream.ReadTimeout = RequestTimeoutMs;
                string head = ReadRequestHead(stream);
                if (head.Length == 0)
                {
                    tcp.Close();
                    return;
                }

                string method;
                string target;
                string requestLine = head;
                int lineEnd = head.IndexOf("\r\n", StringComparison.Ordinal);
                if (lineEnd >= 0) requestLine = head.Substring(0, lineEnd);
                string[] parts = requestLine.Split(' ');
                if (parts.Length < 2)
                {
                    tcp.Close();
                    return;
                }
                method = parts[0].ToUpperInvariant();
                target = parts[1];
                string origin = ReadHeaderValue(head, "Origin");

                if (method == "OPTIONS")
                {
                    WriteResponse(stream, "204 No Content", null, origin, true);
                    tcp.Close();
                    return;
                }

                if (method != "GET")
                {
                    WriteResponse(stream, "405 Method Not Allowed", "text/plain; charset=utf-8", origin, false, "Method Not Allowed");
                    tcp.Close();
                    return;
                }

                string path = target;
                long since = 0;
                int queryStart = target.IndexOf('?');
                if (queryStart >= 0)
                {
                    path = target.Substring(0, queryStart);
                    since = ReadSince(target.Substring(queryStart + 1));
                }

                if (path != "/live")
                {
                    if (path == "/status")
                    {
                        WriteResponse(stream, "200 OK", "application/json; charset=utf-8", origin, false, BuildStatusJson());
                    }
                    else
                    {
                        WriteResponse(stream, "404 Not Found", "text/plain; charset=utf-8", origin, false, "Not Found");
                    }
                    tcp.Close();
                    return;
                }

                WriteStreamHead(stream, origin);
                handedOff = AttachClient(tcp, since);
                if (!handedOff) tcp.Close();
            }
            catch
            {
            }
            finally
            {
                if (!handedOff)
                {
                    try { tcp.Close(); }
                    catch { }
                }
            }
        }

        private static bool AttachClient(TcpClient tcp, long since)
        {
            var client = new Client { Tcp = tcp, Queue = new BlockingCollection<byte[]>(_queueCapacity) };
            lock (Sync)
            {
                if (!_running)
                {
                    return false;
                }

                long last = _seq;
                if (since < 0 || since > last) since = 0;
                bool reset = since == 0;
                if (!reset && _headerSeq > since) reset = true;
                long first = Ring.Count > 0 ? Ring.First.Value.Seq : last + 1;
                if (!reset && since + 1 < first) reset = true;
                // A resetting client drops its copy of the run, so the replay has
                // to start at the oldest event still buffered, not at its cursor.
                if (reset) since = first - 1;

                string hello = "{\"t\":\"hello\",\"v\":" + ProtocolVersion + ",\"seq\":" + last + ",\"head\":" + _headerSeq + ",\"session\":" + _session + ",\"reset\":" + (reset ? "true" : "false") + "}";
                client.Queue.TryAdd(Encode(hello));
                for (LinkedListNode<Entry> node = Ring.First; node != null; node = node.Next)
                {
                    if (node.Value.Seq > since) client.Queue.TryAdd(node.Value.Line);
                }
                Clients.Add(client);
            }

            var pump = new Thread(() => Pump(client))
            {
                IsBackground = true,
                Name = "TimingShow.LiveHitPump"
            };
            pump.Start();
            return true;
        }

        private static void Pump(Client client)
        {
            try
            {
                NetworkStream stream = client.Tcp.GetStream();
                while (!client.Closed && _running)
                {
                    byte[] line;
                    if (!client.Queue.TryTake(out line, _heartbeatMs))
                    {
                        line = Encode("{\"t\":\"ping\",\"ts\":" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + "}");
                    }
                    WriteChunk(stream, line);
                }
            }
            catch
            {
            }
            finally
            {
                try
                {
                    byte[] tail = Encoding.ASCII.GetBytes("0\r\n\r\n");
                    NetworkStream stream = client.Tcp.GetStream();
                    stream.Write(tail, 0, tail.Length);
                    stream.Flush();
                }
                catch { }
                CloseClient(client);
            }
        }

        private static readonly byte[] ChunkTerminator = { 13, 10 };

        private static void WriteChunk(NetworkStream stream, byte[] payload)
        {
            byte[] size = Encoding.ASCII.GetBytes(payload.Length.ToString("x", CultureInfo.InvariantCulture) + "\r\n");
            stream.Write(size, 0, size.Length);
            stream.Write(payload, 0, payload.Length);
            stream.Write(ChunkTerminator, 0, ChunkTerminator.Length);
            stream.Flush();
        }

        private static void CloseClient(Client client)
        {
            if (client == null) return;
            client.Closed = true;
            // The stream thread can end without another hit ever being published,
            // so the client has to leave the list here rather than in PublishLocked.
            lock (Sync)
            {
                Clients.Remove(client);
            }
            try { client.Queue.CompleteAdding(); }
            catch { }
            try { client.Tcp.Close(); }
            catch { }
        }

        private static string ReadRequestHead(NetworkStream stream)
        {
            var builder = new StringBuilder(512);
            var buffer = new byte[1];
            while (builder.Length < MaxHeaderBytes)
            {
                int read = stream.Read(buffer, 0, 1);
                if (read <= 0) break;
                builder.Append((char)buffer[0]);
                int length = builder.Length;
                if (length >= 4 && builder[length - 1] == '\n' && builder[length - 2] == '\r' && builder[length - 3] == '\n' && builder[length - 4] == '\r')
                {
                    break;
                }
            }
            return builder.ToString();
        }

        private static string ReadHeaderValue(string head, string name)
        {
            string[] lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                if (string.Equals(line.Substring(0, colon).Trim(), name, StringComparison.OrdinalIgnoreCase))
                {
                    return line.Substring(colon + 1).Trim();
                }
            }
            return null;
        }

        private static long ReadSince(string query)
        {
            string[] parts = query.Split('&');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (!part.StartsWith("since=", StringComparison.OrdinalIgnoreCase)) continue;
                long value;
                if (long.TryParse(part.Substring(6), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)) return value;
            }
            return 0;
        }

        private static bool IsAllowedOrigin(string origin)
        {
            if (string.IsNullOrEmpty(origin)) return false;
            if (origin == "null") return true;
            if (string.Equals(origin, AnalyzerOrigin, StringComparison.OrdinalIgnoreCase)) return true;
            if (origin.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase)) return true;
            if (origin.StartsWith("https://localhost", StringComparison.OrdinalIgnoreCase)) return true;
            if (origin.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase)) return true;
            if (origin.StartsWith("https://127.0.0.1", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static void WriteStreamHead(NetworkStream stream, string origin)
        {
            var builder = new StringBuilder(256);
            builder.Append("HTTP/1.1 200 OK\r\n");
            builder.Append("Content-Type: ").Append(ContentType).Append("\r\n");
            builder.Append("Cache-Control: no-store\r\n");
            builder.Append("X-Accel-Buffering: no\r\n");
            builder.Append("Transfer-Encoding: chunked\r\n");
            builder.Append("Connection: keep-alive\r\n");
            builder.Append("Access-Control-Allow-Private-Network: true\r\n");
            if (IsAllowedOrigin(origin))
            {
                builder.Append("Access-Control-Allow-Origin: ").Append(origin).Append("\r\n");
                builder.Append("Vary: Origin\r\n");
            }
            builder.Append("\r\n");
            byte[] head = Encoding.ASCII.GetBytes(builder.ToString());
            stream.Write(head, 0, head.Length);
            stream.Flush();
        }

        private static void WriteResponse(NetworkStream stream, string status, string contentType, string origin, bool allowHeaders, string body = null)
        {
            byte[] payload = string.IsNullOrEmpty(body) ? new byte[0] : Encoding.UTF8.GetBytes(body);
            var builder = new StringBuilder(256);
            builder.Append("HTTP/1.1 ").Append(status).Append("\r\n");
            if (contentType != null) builder.Append("Content-Type: ").Append(contentType).Append("\r\n");
            builder.Append("Cache-Control: no-store\r\n");
            builder.Append("Connection: close\r\n");
            builder.Append("Access-Control-Allow-Private-Network: true\r\n");
            if (allowHeaders)
            {
                builder.Append("Access-Control-Allow-Methods: GET, OPTIONS\r\n");
                builder.Append("Access-Control-Allow-Headers: Content-Type\r\n");
                builder.Append("Access-Control-Max-Age: 600\r\n");
            }
            if (IsAllowedOrigin(origin))
            {
                builder.Append("Access-Control-Allow-Origin: ").Append(origin).Append("\r\n");
                builder.Append("Vary: Origin\r\n");
            }
            builder.Append("Content-Length: ").Append(payload.Length).Append("\r\n");
            builder.Append("\r\n");
            byte[] head = Encoding.ASCII.GetBytes(builder.ToString());
            stream.Write(head, 0, head.Length);
            if (payload.Length > 0) stream.Write(payload, 0, payload.Length);
            stream.Flush();
        }

        private static string BuildStatusJson()
        {
            lock (Sync)
            {
                var builder = new StringBuilder(256);
                builder.Append("{\"running\":").Append(_running ? "true" : "false");
                builder.Append(",\"port\":").Append(_port);
                builder.Append(",\"seq\":").Append(_seq);
                builder.Append(",\"head\":").Append(_headerSeq);
                builder.Append(",\"session\":").Append(_session);
                builder.Append(",\"hits\":").Append(_sessionHits);
                builder.Append(",\"live\":").Append(_headerLine != null && !_sessionEnded ? "true" : "false");
                builder.Append(",\"host\":\"").Append(Escape(_host)).Append('"');
                builder.Append(",\"clients\":").Append(Clients.Count);
                builder.Append(",\"buffered\":").Append(Ring.Count);
                builder.Append(",\"formatVersion\":").Append(Logging.TimingLogger.FormatVersion);
                builder.Append(",\"analyzer\":\"").Append(Escape(LogAnalyzerBridge.AnalyzerUrl)).Append("\"");
                builder.Append('}');
                return builder.ToString();
            }
        }

        private static string BuildHeaderLine(long seq, string levelPath, string songName, double bpm, double speed, double pitch, bool isAngle, int difficulty, int playerCount)
        {
            var builder = new StringBuilder(512);
            builder.Append("{\"t\":\"header\",\"seq\":").Append(seq).Append(",\"session\":").Append(_session).Append(",\"data\":{");
            builder.Append("\"songName\":\"").Append(Escape(songName)).Append("\",");
            builder.Append("\"levelPath\":\"").Append(Escape(levelPath)).Append("\",");
            builder.Append("\"timestamp\":").Append(DateTimeOffset.UtcNow.ToUnixTimeSeconds()).Append(',');
            builder.Append("\"bpm\":").Append(Num(bpm)).Append(',');
            builder.Append("\"speed\":").Append(Num(speed)).Append(',');
            builder.Append("\"pitch\":").Append(Num(pitch)).Append(',');
            builder.Append("\"isAngle\":").Append(isAngle ? "true" : "false").Append(',');
            builder.Append("\"formatVersion\":").Append(Logging.TimingLogger.FormatVersion).Append(',');
            builder.Append("\"hitMarginVersion\":\"").Append(HitMarginCompat.Version).Append("\",");
            builder.Append("\"judgeCodeVersion\":").Append(HitMarginCompat.JudgeCodeVersion).Append(',');
            builder.Append("\"difficulty\":").Append(difficulty).Append(',');
            builder.Append("\"playerCount\":").Append(playerCount);
            builder.Append(",\"live\":true}}");
            return builder.ToString();
        }

        private static string BuildHitLine(long seq, int playerId, double timing, double angle, int rawMarginCode, int judgeCode, bool isXP, int floorId, double tbpm, double cbpm, double speed, double pitch, float marginScale, int precision)
        {
            var builder = new StringBuilder(192);
            builder.Append("{\"t\":\"hit\",\"seq\":").Append(seq).Append(",\"session\":").Append(_session).Append(",\"p\":").Append(playerId).Append(",\"d\":[");
            double songTime = Players.Get(playerId).LastSongTimeMs;
            if (double.IsNaN(songTime) || double.IsInfinity(songTime) || songTime < 0) builder.Append("null");
            else builder.Append(songTime.ToString("F3", CultureInfo.InvariantCulture));
            builder.Append(',').Append((_sessionAngle ? angle : timing).ToString("F" + precision, CultureInfo.InvariantCulture));
            builder.Append(',').Append(rawMarginCode);
            builder.Append(',').Append(judgeCode);
            builder.Append(',').Append(isXP ? 1 : 0);
            // Disabled payload fields stay in place as nulls: the tuple is
            // positional, so dropping a column would shift every later one.
            Settings settings = ModContext.Settings;
            bool pushAngle = settings == null || settings.LiveServerPushAngle;
            bool pushScale = settings == null || settings.LiveServerPushMarginScale;
            bool pushTempo = settings == null || settings.LiveServerPushTempo;
            bool hasParams = tbpm > 0 && speed > 0 && pitch > 0;
            builder.Append(',');
            if (pushAngle && hasParams && !double.IsNaN(angle) && !double.IsInfinity(angle)) builder.Append(angle.ToString("F4", CultureInfo.InvariantCulture));
            else builder.Append("null");
            builder.Append(',');
            if (hasParams) builder.Append(Num(speed)); else builder.Append("null");
            builder.Append(',');
            if (hasParams) builder.Append(Num(pitch)); else builder.Append("null");
            builder.Append(',').Append(floorId >= 0 ? floorId : -1);
            builder.Append(',');
            if (!pushScale) builder.Append("null");
            else if (marginScale > 0 && !float.IsInfinity(marginScale)) builder.Append(marginScale.ToString("R", CultureInfo.InvariantCulture));
            else builder.Append('1');
            builder.Append(',');
            if (pushTempo && hasParams) builder.Append(Num(tbpm)); else builder.Append("null");
            builder.Append(',');
            if (pushTempo && cbpm > 0 && !double.IsInfinity(cbpm)) builder.Append(Num(cbpm)); else builder.Append("null");
            builder.Append("]}");
            return builder.ToString();
        }

        private static string Num(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "null";
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        public static bool IsValidAddress(string address)
        {
            IPAddress ip;
            return TryParseAddress(address ?? string.Empty, out ip);
        }

        public static bool IsLoopbackAddress(string address)
        {
            IPAddress ip;
            if (!TryParseAddress(address ?? string.Empty, out ip)) return false;
            return IPAddress.IsLoopback(ip);
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static bool TryParseAddress(string address, out IPAddress ip)
        {
            if (string.Equals(address, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                ip = IPAddress.Loopback;
                return true;
            }
            return IPAddress.TryParse(address, out ip);
        }

        private static string DisplayHost(IPAddress bound)
        {
            if (bound.Equals(IPAddress.Any) || bound.Equals(IPAddress.IPv6Any)) return LanAddress();
            return FormatHost(bound.ToString());
        }

        private static string FormatHost(string address)
        {
            return address.IndexOf(':') >= 0 ? "[" + address + "]" : address;
        }

        private static string LanAddress()
        {
            try
            {
                NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < interfaces.Length; i++)
                {
                    NetworkInterface nic = interfaces[i];
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (UnicastIPAddressInformation info in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (info.Address.AddressFamily == AddressFamily.InterNetwork) return info.Address.ToString();
                    }
                }
            }
            catch
            {
            }
            return IPAddress.Any.ToString();
        }

        private static byte[] Encode(string line)
        {
            return Encoding.UTF8.GetBytes(line + "\n");
        }

        private static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var builder = new StringBuilder(value.Length + 8);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '"': builder.Append("\\\""); break;
                    case '\\': builder.Append("\\\\"); break;
                    case '\n': builder.Append("\\n"); break;
                    case '\r': builder.Append("\\r"); break;
                    case '\t': builder.Append("\\t"); break;
                    default:
                        if (c < ' ') builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else builder.Append(c);
                        break;
                }
            }
            return builder.ToString();
        }
    }
}
