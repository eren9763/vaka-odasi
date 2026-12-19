using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

#if !UNITY_WEBGL || UNITY_EDITOR
using System.Net.WebSockets;
#endif

namespace VakaOdasi.Networking
{
    public sealed class UnityJsonWireSerializer : IWireJsonSerializer
    {
        public string ToJson<T>(T obj) => JsonUtility.ToJson(obj);
        public T FromJson<T>(string json) => JsonUtility.FromJson<T>(json);
    }

    /// <summary>
    /// WebGL tarayıcısında yerel JavaScript WebSocket (.jslib),
    /// Android / Editor / Standalone platformlarında .NET ClientWebSocket kullanan
    /// birleşik taşıma katmanı.
    /// </summary>
    public sealed class CrossPlatformWebSocketTransport : INetworkClientTransport
    {
        public bool IsConnected { get; private set; }
        public event Action OnConnected;
        public event Action<string> OnDisconnected;
        public event Action<string> OnRawMessageReceived;

        // Ağ hata simülasyonu (gecikme ve paket kaybı testleri için)
        public int SimulatedLatencyMs { get; set; }
        public float SimulatedPacketLossRatio { get; set; }

        private readonly ConcurrentQueue<string> inboundQueue = new ConcurrentQueue<string>();
        private volatile bool pendingConnectNotification;
        private volatile string pendingDisconnectReason;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int VakaWs_Create(string url);
        [DllImport("__Internal")] private static extern int VakaWs_GetStatus(int id);
        [DllImport("__Internal")] private static extern int VakaWs_Send(int id, string msg);
        [DllImport("__Internal")] private static extern string VakaWs_PollMessage(int id);
        [DllImport("__Internal")] private static extern void VakaWs_Close(int id);

        private int webglSocketId = -1;
        private bool webglWasOpen;
#else
        private ClientWebSocket nativeSocket;
        private CancellationTokenSource cts;
#endif

        public void Connect(string endpointUrl)
        {
            Disconnect();
            if (string.IsNullOrWhiteSpace(endpointUrl)) return;

#if UNITY_WEBGL && !UNITY_EDITOR
            webglWasOpen = false;
            webglSocketId = VakaWs_Create(endpointUrl.Trim());
#else
            cts = new CancellationTokenSource();
            nativeSocket = new ClientWebSocket();
            _ = RunNativeConnectLoopAsync(endpointUrl.Trim(), nativeSocket, cts.Token);
#endif
        }

        public void SendRaw(string wireMessage)
        {
            if (!IsConnected || string.IsNullOrEmpty(wireMessage)) return;

            if (SimulatedPacketLossRatio > 0f && UnityEngine.Random.value < SimulatedPacketLossRatio)
            {
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            if (webglSocketId > 0)
            {
                VakaWs_Send(webglSocketId, wireMessage);
            }
#else
            ClientWebSocket sock = nativeSocket;
            CancellationToken token = cts != null ? cts.Token : CancellationToken.None;
            if (sock != null && sock.State == WebSocketState.Open)
            {
                int delay = SimulatedLatencyMs;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        if (delay > 0) await Task.Delay(delay, token);
                        byte[] bytes = Encoding.UTF8.GetBytes(wireMessage);
                        await sock.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
                    }
                    catch
                    {
                    }
                }, token);
            }
#endif
        }

        public void Disconnect()
        {
            bool wasConnected = IsConnected;
            IsConnected = false;

#if UNITY_WEBGL && !UNITY_EDITOR
            if (webglSocketId > 0)
            {
                VakaWs_Close(webglSocketId);
                webglSocketId = -1;
            }
            webglWasOpen = false;
#else
            try { cts?.Cancel(); } catch { }
            try { nativeSocket?.Abort(); nativeSocket?.Dispose(); } catch { }
            nativeSocket = null;
            cts = null;
#endif
            if (wasConnected)
            {
                OnDisconnected?.Invoke("Bağlantı kapatıldı.");
            }
        }

        public void Poll()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (webglSocketId > 0)
            {
                int status = VakaWs_GetStatus(webglSocketId);
                if (status == 1 && !webglWasOpen)
                {
                    webglWasOpen = true;
                    IsConnected = true;
                    OnConnected?.Invoke();
                }
                else if (status == 2)
                {
                    bool wasOpen = webglWasOpen;
                    webglWasOpen = false;
                    IsConnected = false;
                    VakaWs_Close(webglSocketId);
                    webglSocketId = -1;
                    if (wasOpen)
                    {
                        OnDisconnected?.Invoke("Sunucu bağlantısı kesildi.");
                    }
                    else
                    {
                        OnDisconnected?.Invoke("Sunucuya ulaşılamadı.");
                    }
                }

                while (webglSocketId > 0)
                {
                    string msg = VakaWs_PollMessage(webglSocketId);
                    if (string.IsNullOrEmpty(msg)) break;
                    OnRawMessageReceived?.Invoke(msg);
                }
            }
#else
            if (pendingConnectNotification)
            {
                pendingConnectNotification = false;
                IsConnected = true;
                OnConnected?.Invoke();
            }

            if (pendingDisconnectReason != null)
            {
                string reason = pendingDisconnectReason;
                pendingDisconnectReason = null;
                IsConnected = false;
                OnDisconnected?.Invoke(reason);
            }

            while (inboundQueue.TryDequeue(out string msg))
            {
                OnRawMessageReceived?.Invoke(msg);
            }
#endif
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private async Task RunNativeConnectLoopAsync(string url, ClientWebSocket socket, CancellationToken token)
        {
            try
            {
                await socket.ConnectAsync(new Uri(url), token);
                pendingConnectNotification = true;

                byte[] buffer = new byte[32768];
                StringBuilder sb = new StringBuilder();

                while (!token.IsCancellationRequested && socket.State == WebSocketState.Open)
                {
                    WebSocketReceiveResult res = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                    if (res.MessageType == WebSocketMessageType.Close)
                    {
                        pendingDisconnectReason = "Sunucu bağlantıyı kapattı.";
                        break;
                    }

                    sb.Append(Encoding.UTF8.GetString(buffer, 0, res.Count));
                    if (res.EndOfMessage)
                    {
                        string complete = sb.ToString();
                        sb.Clear();
                        if (SimulatedLatencyMs > 0)
                        {
                            _ = Task.Run(async () =>
                            {
                                await Task.Delay(SimulatedLatencyMs, token);
                                inboundQueue.Enqueue(complete);
                            }, token);
                        }
                        else
                        {
                            inboundQueue.Enqueue(complete);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    pendingDisconnectReason = "Bağlantı hatası: " + ex.Message;
                }
            }
        }
#endif
    }
}
