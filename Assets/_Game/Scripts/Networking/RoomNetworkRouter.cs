using System;
using System.Collections.Generic;

namespace VakaOdasi.Networking
{
    public interface IWireJsonSerializer
    {
        string ToJson<T>(T obj);
        T FromJson<T>(string json);
    }

    [Serializable]
    public sealed class WireMessageEnvelope
    {
        public string msgType;
        public string requestId;
        public string authToken;
        public string payloadJson;
    }

    [Serializable]
    public sealed class SetReadyWirePayload
    {
        public string roomCode;
        public bool isReady;
    }

    [Serializable]
    public sealed class RoomCodeWirePayload
    {
        public string roomCode;
        public bool intentional;
    }

    [Serializable]
    public sealed class QueryPublicRoomsWirePayload
    {
        public bool joinableOnly;
    }

    [Serializable]
    public sealed class PublicRoomsResultWirePayload
    {
        public List<PublicRoomListingDto> rooms = new List<PublicRoomListingDto>();
    }

    /// <summary>
    /// Sunucu taşıma katmanından (WebSocket / TCP) gelen ham mesajları
    /// AuthoritativeRoomServerEngine metodlarına yönlendiren ve oda üyelerine yayın yapan yönlendirici.
    /// Şifre içeren ham mesajları asla loglamaz.
    /// </summary>
    public sealed class RoomNetworkRouter
    {
        private readonly AuthoritativeRoomServerEngine engine;
        private readonly IWireJsonSerializer serializer;
        private readonly object connSync = new object();

        private readonly Dictionary<string, string> memberIdByConnectionId = new Dictionary<string, string>();
        private readonly Dictionary<string, string> roomCodeByConnectionId = new Dictionary<string, string>();
        private readonly Dictionary<string, Action<string>> senderByConnectionId = new Dictionary<string, Action<string>>();

        public AuthoritativeRoomServerEngine Engine { get { return engine; } }

        public RoomNetworkRouter(AuthoritativeRoomServerEngine serverEngine, IWireJsonSerializer jsonSerializer)
        {
            engine = serverEngine;
            serializer = jsonSerializer;

            engine.OnRoomStateBroadcast += BroadcastRoomState;
            engine.OnRoomTimeWarning += BroadcastTimeWarning;
            engine.OnRoomExpired += BroadcastRoomExpired;
        }

        public void RegisterConnection(string connectionId, Action<string> sendCallback)
        {
            lock (connSync)
            {
                senderByConnectionId[connectionId] = sendCallback;
            }
        }

        public void UnregisterConnection(string connectionId, long serverNowUnixMs)
        {
            string memberId = null;
            string roomCode = null;

            lock (connSync)
            {
                senderByConnectionId.Remove(connectionId);
                if (memberIdByConnectionId.TryGetValue(connectionId, out memberId))
                {
                    memberIdByConnectionId.Remove(connectionId);
                }
                if (roomCodeByConnectionId.TryGetValue(connectionId, out roomCode))
                {
                    roomCodeByConnectionId.Remove(connectionId);
                }
            }

            if (!string.IsNullOrEmpty(memberId))
            {
                // Beklenmeyen soket kapanması = intentional: false (15s belge ve 120s koltuk toleransı devreye girer)
                engine.HandleMemberLeaveOrDisconnect(memberId, roomCode, false, serverNowUnixMs);
            }
        }

        public void HandleIncomingWireMessage(string connectionId, string remoteEndpointKey, string rawWireJson, long serverNowUnixMs)
        {
            if (string.IsNullOrWhiteSpace(rawWireJson)) return;

            WireMessageEnvelope env;
            try
            {
                env = serializer.FromJson<WireMessageEnvelope>(rawWireJson);
            }
            catch
            {
                return;
            }

            if (env == null || string.IsNullOrEmpty(env.msgType)) return;

            switch (env.msgType)
            {
                case "auth.hello":
                {
                    var req = SafeDeserialize<AuthHelloPayload>(env.payloadJson);
                    AuthWelcomePayload res = engine.Auth.Authenticate(req, serverNowUnixMs);
                    if (res.success)
                    {
                        lock (connSync)
                        {
                            memberIdByConnectionId[connectionId] = res.memberId;
                        }
                    }
                    Reply(connectionId, "auth.welcome", env.requestId, res);
                    break;
                }

                case "directory.list":
                {
                    var req = SafeDeserialize<QueryPublicRoomsWirePayload>(env.payloadJson);
                    bool joinableOnly = req != null && req.joinableOnly;
                    var res = new PublicRoomsResultWirePayload
                    {
                        rooms = engine.QueryPublicRooms(joinableOnly)
                    };
                    Reply(connectionId, "directory.list.result", env.requestId, res);
                    break;
                }

                case "room.create":
                {
                    var req = SafeDeserialize<CreateRoomPayload>(env.payloadJson);
                    RoomJoinResultPayload res = engine.CreateRoom(env.authToken, req, serverNowUnixMs);
                    // Düz metin şifre referansını anında temizle
                    if (req != null) req.plainPassword = null;

                    if (res.success)
                    {
                        BindConnectionToRoom(connectionId, env.authToken, res.roomCode);
                    }
                    Reply(connectionId, "room.join.result", env.requestId, res);
                    break;
                }

                case "room.join":
                {
                    var req = SafeDeserialize<JoinRoomPayload>(env.payloadJson);
                    RoomJoinResultPayload res = engine.JoinRoom(env.authToken, remoteEndpointKey, req, serverNowUnixMs);
                    if (req != null) req.plainPassword = null;

                    if (res.success)
                    {
                        BindConnectionToRoom(connectionId, env.authToken, res.roomCode);
                    }
                    Reply(connectionId, "room.join.result", env.requestId, res);
                    break;
                }

                case "room.select_char":
                {
                    var req = SafeDeserialize<SelectCharacterPayload>(env.payloadJson);
                    SelectCharacterResultPayload res = engine.SelectCharacter(env.authToken, req, serverNowUnixMs);
                    Reply(connectionId, "room.select_char.result", env.requestId, res);
                    break;
                }

                case "room.ready":
                {
                    var req = SafeDeserialize<SetReadyWirePayload>(env.payloadJson);
                    if (req != null)
                    {
                        engine.SetReady(env.authToken, req.roomCode, req.isReady, serverNowUnixMs);
                    }
                    break;
                }

                case "room.start":
                {
                    var req = SafeDeserialize<RoomCodeWirePayload>(env.payloadJson);
                    StartSessionResultPayload res = engine.StartSession(env.authToken, req != null ? req.roomCode : string.Empty, serverNowUnixMs);
                    Reply(connectionId, "room.start.result", env.requestId, res);
                    break;
                }

                case "room.leave":
                {
                    var req = SafeDeserialize<RoomCodeWirePayload>(env.payloadJson);
                    string memberId;
                    string ignoredNick;
                    if (engine.Auth.TryValidateToken(env.authToken, out memberId, out ignoredNick))
                    {
                        bool intentional = req == null || req.intentional;
                        lock (connSync)
                        {
                            roomCodeByConnectionId.Remove(connectionId);
                        }
                        engine.HandleMemberLeaveOrDisconnect(memberId, req != null ? req.roomCode : string.Empty, intentional, serverNowUnixMs);
                    }
                    Reply(connectionId, "room.left", env.requestId, new RoomCodeWirePayload { roomCode = req != null ? req.roomCode : string.Empty, intentional = true });
                    break;
                }

                case "player.pose":
                {
                    var req = SafeDeserialize<PlayerPosePayload>(env.payloadJson);
                    if (req != null && engine.UpdatePlayerPose(env.authToken, req, serverNowUnixMs))
                    {
                        RoomStateSnapshotDto snap = engine.GetRoomSnapshot(env.authToken, req.roomCode, serverNowUnixMs);
                        if (snap != null)
                        {
                            BroadcastRoomState(req.roomCode, snap);
                        }
                    }
                    break;
                }

                case "evidence.acquire":
                {
                    var req = SafeDeserialize<AcquireEvidencePayload>(env.payloadJson);
                    AcquireEvidenceResultPayload res = engine.AcquireEvidence(env.authToken, req, serverNowUnixMs);
                    Reply(connectionId, "evidence.acquire.result", env.requestId, res);
                    break;
                }

                case "evidence.release":
                {
                    var req = SafeDeserialize<ReleaseEvidencePayload>(env.payloadJson);
                    ReleaseEvidenceResultPayload res = engine.ReleaseEvidence(env.authToken, req, serverNowUnixMs);
                    Reply(connectionId, "evidence.release.result", env.requestId, res);
                    break;
                }

                case "annotation.submit":
                {
                    var req = SafeDeserialize<SubmitAnnotationOpPayload>(env.payloadJson);
                    SubmitAnnotationResultPayload res = engine.SubmitAnnotationOp(env.authToken, req, serverNowUnixMs);
                    Reply(connectionId, "annotation.submit.result", env.requestId, res);
                    break;
                }
            }
        }

        private void BindConnectionToRoom(string connectionId, string authToken, string roomCode)
        {
            string memberId;
            string ignoredNick;
            if (engine.Auth.TryValidateToken(authToken, out memberId, out ignoredNick))
            {
                lock (connSync)
                {
                    memberIdByConnectionId[connectionId] = memberId;
                    roomCodeByConnectionId[connectionId] = roomCode;
                }
            }
        }

        private void Reply<T>(string connectionId, string msgType, string requestId, T payload)
        {
            Action<string> sender = null;
            lock (connSync)
            {
                senderByConnectionId.TryGetValue(connectionId, out sender);
            }
            if (sender == null) return;

            var env = new WireMessageEnvelope
            {
                msgType = msgType,
                requestId = requestId ?? string.Empty,
                authToken = string.Empty,
                payloadJson = payload != null ? serializer.ToJson(payload) : "{}"
            };

            try
            {
                sender(serializer.ToJson(env));
            }
            catch
            {
            }
        }

        private void BroadcastRoomState(string roomCode, RoomStateSnapshotDto snapshot)
        {
            BroadcastToRoom(roomCode, "room.snapshot", snapshot);
        }

        private void BroadcastTimeWarning(string roomCode, SessionTimeWarningPayload warning)
        {
            BroadcastToRoom(roomCode, "session.time_warning", warning);
        }

        private void BroadcastRoomExpired(string roomCode, SessionExpiredPayload expired)
        {
            BroadcastToRoom(roomCode, "session.expired", expired);
        }

        private void BroadcastToRoom<T>(string roomCode, string msgType, T payload)
        {
            if (string.IsNullOrEmpty(roomCode)) return;
            var targets = new List<Action<string>>();

            lock (connSync)
            {
                foreach (var kv in roomCodeByConnectionId)
                {
                    Action<string> cb;
                    if (string.Equals(kv.Value, roomCode, StringComparison.OrdinalIgnoreCase) &&
                        senderByConnectionId.TryGetValue(kv.Key, out cb))
                    {
                        targets.Add(cb);
                    }
                }
            }

            if (targets.Count == 0) return;

            var env = new WireMessageEnvelope
            {
                msgType = msgType,
                requestId = string.Empty,
                authToken = string.Empty,
                payloadJson = serializer.ToJson(payload)
            };
            string raw = serializer.ToJson(env);

            for (int i = 0; i < targets.Count; i++)
            {
                try { targets[i](raw); } catch { }
            }
        }

        private T SafeDeserialize<T>(string json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                return serializer.FromJson<T>(json);
            }
            catch
            {
                return null;
            }
        }
    }
}
