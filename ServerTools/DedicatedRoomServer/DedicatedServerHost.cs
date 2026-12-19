using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using VakaOdasi.Networking;

namespace VakaOdasi.DedicatedServer
{
    public sealed class DotNetJavaScriptWireSerializer : IWireJsonSerializer
    {
        private readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
        public string ToJson<T>(T obj) { return js.Serialize(obj); }
        public T FromJson<T>(string json) { return js.Deserialize<T>(json); }
    }

    /// <summary>
    /// Yönetici izni gerektirmeyen, saf TcpListener tabanlı RFC 6455 WebSocket bağımsız oyun otorite sunucusu.
    /// Hem Unity WebGL tarayıcı istemcileri, hem Android istemcileri hem de ayrı süreç ağ testleri doğrudan bağlanır.
    /// </summary>
    public static class DedicatedServerHost
    {
        private static volatile bool isRunning = true;

        public static int Main(string[] args)
        {
            int port = 7778;
            var config = new ServerSessionConfig();
            long virtualClockOffsetMs = 0;

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--port" && i + 1 < args.Length) int.TryParse(args[++i], out port);
                else if (args[i] == "--doc-grace" && i + 1 < args.Length) double.TryParse(args[++i], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out config.DocumentDropGraceSeconds);
                else if (args[i] == "--seat-grace" && i + 1 < args.Length) double.TryParse(args[++i], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out config.SeatReconnectGraceSeconds);
                else if (args[i] == "--default-duration" && i + 1 < args.Length) int.TryParse(args[++i], out config.DefaultCaseDurationSeconds);
            }

            var serializer = new DotNetJavaScriptWireSerializer();
            var engine = new AuthoritativeRoomServerEngine(config);
            var router = new RoomNetworkRouter(engine, serializer);

            TcpListener listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            Console.WriteLine(string.Format("[VakaOdasi DedicatedServer] Listening WebSocket on ws://127.0.0.1:{0} (DocGrace={1}s, SeatGrace={2}s)", port, config.DocumentDropGraceSeconds, config.SeatReconnectGraceSeconds));
            Console.Out.Flush();

            Console.CancelKeyPress += (sender, e) =>
            {
                e.Cancel = true;
                isRunning = false;
                try { listener.Stop(); } catch { }
            };

            // Sunucu otoriter Tick döngüsü (100ms aralıkla süre sonu, 30/10/5 dk uyarısı ve 15s/120s kopma toleranslarını işler)
            Thread tickThread = new Thread(() =>
            {
                while (isRunning)
                {
                    long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + Interlocked.Read(ref virtualClockOffsetMs);
                    try { engine.TickServer(nowMs); } catch { }
                    Thread.Sleep(100);
                }
            }) { IsBackground = true };
            tickThread.Start();

            int connSeq = 0;
            while (isRunning)
            {
                TcpClient tcp;
                try
                {
                    tcp = listener.AcceptTcpClient();
                }
                catch
                {
                    if (!isRunning) break;
                    continue;
                }

                int idNum = Interlocked.Increment(ref connSeq);
                string connId = "conn_" + idNum;
                Thread clientThread = new Thread(() => HandleWebSocketClient(tcp, connId, router, () => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + Interlocked.Read(ref virtualClockOffsetMs), deltaMs => Interlocked.Add(ref virtualClockOffsetMs, deltaMs)))
                {
                    IsBackground = true
                };
                clientThread.Start();
            }

            return 0;
        }

        private static void HandleWebSocketClient(TcpClient tcp, string connId, RoomNetworkRouter router, Func<long> clockNow, Action<long> advanceTestClock)
        {
            string remoteIp = "127.0.0.1";
            try
            {
                IPEndPoint ep = tcp.Client.RemoteEndPoint as IPEndPoint;
                if (ep != null) remoteIp = ep.Address.ToString();
                tcp.NoDelay = true;
                NetworkStream stream = tcp.GetStream();

                if (!PerformWebSocketHandshake(stream))
                {
                    tcp.Close();
                    return;
                }

                object writeLock = new object();
                router.RegisterConnection(connId, msg =>
                {
                    byte[] frame = EncodeWebSocketTextFrame(msg);
                    lock (writeLock)
                    {
                        stream.Write(frame, 0, frame.Length);
                        stream.Flush();
                    }
                });

                while (isRunning && tcp.Connected)
                {
                    bool closeRequested;
                    bool isPing;
                    byte[] pingPayload;
                    string text = ReadWebSocketTextFrame(stream, out closeRequested, out isPing, out pingPayload);
                    if (closeRequested)
                    {
                        break;
                    }
                    if (isPing)
                    {
                        byte[] pong = EncodeWebSocketControlFrame(0xA, pingPayload ?? new byte[0]);
                        lock (writeLock) { stream.Write(pong, 0, pong.Length); stream.Flush(); }
                        continue;
                    }
                    if (text == null)
                    {
                        continue;
                    }

                    if (text.StartsWith("__TEST_ADVANCE_CLOCK_MS__:", StringComparison.Ordinal))
                    {
                        long addMs;
                        if (long.TryParse(text.Substring("__TEST_ADVANCE_CLOCK_MS__:".Length), out addMs))
                        {
                            advanceTestClock(addMs);
                            router.Engine.TickServer(clockNow());
                        }
                        continue;
                    }

                    router.HandleIncomingWireMessage(connId, remoteIp + ":" + connId, text, clockNow());
                }
            }
            catch
            {
            }
            finally
            {
                router.UnregisterConnection(connId, clockNow());
                try { tcp.Close(); } catch { }
            }
        }

        private static bool PerformWebSocketHandshake(NetworkStream stream)
        {
            StringBuilder headerBuilder = new StringBuilder();
            byte[] one = new byte[1];
            while (headerBuilder.Length < 8192)
            {
                int r = stream.Read(one, 0, 1);
                if (r <= 0) return false;
                headerBuilder.Append((char)one[0]);
                int len = headerBuilder.Length;
                if (len >= 4 &&
                    headerBuilder[len - 4] == '\r' &&
                    headerBuilder[len - 3] == '\n' &&
                    headerBuilder[len - 2] == '\r' &&
                    headerBuilder[len - 1] == '\n')
                {
                    break;
                }
            }

            string req = headerBuilder.ToString();
            Match m = Regex.Match(req, "Sec-WebSocket-Key:\\s*(.+?)\\r\\n", RegexOptions.IgnoreCase);
            if (!m.Success) return false;

            string key = m.Groups[1].Value.Trim();
            string acceptRaw = key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
            string acceptBase64;
            using (SHA1 sha1 = SHA1.Create())
            {
                acceptBase64 = Convert.ToBase64String(sha1.ComputeHash(Encoding.ASCII.GetBytes(acceptRaw)));
            }

            string response =
                "HTTP/1.1 101 Switching Protocols\r\n" +
                "Upgrade: websocket\r\n" +
                "Connection: Upgrade\r\n" +
                "Sec-WebSocket-Accept: " + acceptBase64 + "\r\n\r\n";

            byte[] respBytes = Encoding.ASCII.GetBytes(response);
            stream.Write(respBytes, 0, respBytes.Length);
            stream.Flush();
            return true;
        }

        private static string ReadWebSocketTextFrame(Stream stream, out bool closeRequested, out bool isPing, out byte[] controlPayload)
        {
            closeRequested = false;
            isPing = false;
            controlPayload = null;

            int b0 = stream.ReadByte();
            int b1 = stream.ReadByte();
            if (b0 < 0 || b1 < 0)
            {
                closeRequested = true;
                return null;
            }

            int opcode = b0 & 0x0F;
            bool masked = (b1 & 0x80) != 0;
            long payloadLen = b1 & 0x7F;

            if (payloadLen == 126)
            {
                byte[] ext = ReadExact(stream, 2);
                if (ext == null) { closeRequested = true; return null; }
                payloadLen = (ext[0] << 8) | ext[1];
            }
            else if (payloadLen == 127)
            {
                byte[] ext = ReadExact(stream, 8);
                if (ext == null) { closeRequested = true; return null; }
                payloadLen = 0;
                for (int i = 0; i < 8; i++) payloadLen = (payloadLen << 8) | ext[i];
            }

            if (payloadLen < 0 || payloadLen > 4 * 1024 * 1024)
            {
                closeRequested = true;
                return null;
            }

            byte[] maskKey = null;
            if (masked)
            {
                maskKey = ReadExact(stream, 4);
                if (maskKey == null) { closeRequested = true; return null; }
            }

            byte[] payload = ReadExact(stream, (int)payloadLen);
            if (payload == null) { closeRequested = true; return null; }

            if (masked && maskKey != null)
            {
                for (int i = 0; i < payload.Length; i++)
                {
                    payload[i] ^= maskKey[i % 4];
                }
            }

            if (opcode == 0x8) // Close
            {
                closeRequested = true;
                return null;
            }
            if (opcode == 0x9) // Ping
            {
                isPing = true;
                controlPayload = payload;
                return null;
            }
            if (opcode == 0x1) // Text
            {
                return Encoding.UTF8.GetString(payload);
            }

            return null;
        }

        private static byte[] EncodeWebSocketTextFrame(string text)
        {
            byte[] payload = Encoding.UTF8.GetBytes(text ?? string.Empty);
            return EncodeWebSocketControlFrame(0x1, payload);
        }

        private static byte[] EncodeWebSocketControlFrame(byte opcode, byte[] payload)
        {
            int len = payload.Length;
            using (MemoryStream ms = new MemoryStream(len + 10))
            {
                ms.WriteByte((byte)(0x80 | opcode));
                if (len <= 125)
                {
                    ms.WriteByte((byte)len);
                }
                else if (len <= 65535)
                {
                    ms.WriteByte(126);
                    ms.WriteByte((byte)((len >> 8) & 0xFF));
                    ms.WriteByte((byte)(len & 0xFF));
                }
                else
                {
                    ms.WriteByte(127);
                    long l = len;
                    for (int i = 7; i >= 0; i--) ms.WriteByte((byte)((l >> (i * 8)) & 0xFF));
                }
                ms.Write(payload, 0, len);
                return ms.ToArray();
            }
        }

        private static byte[] ReadExact(Stream s, int count)
        {
            byte[] buf = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int r = s.Read(buf, offset, count - offset);
                if (r <= 0) return null;
                offset += r;
            }
            return buf;
        }
    }
}
