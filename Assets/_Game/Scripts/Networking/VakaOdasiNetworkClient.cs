using System;
using System.Collections.Generic;
using UnityEngine;
using VakaOdasi.Data;

namespace VakaOdasi.Networking
{
    public sealed class VakaOdasiNetworkClient : MonoBehaviour
    {
        [SerializeField] private string serverUrl = "ws://127.0.0.1:7778";

        private INetworkClientTransport transport;
        private IWireJsonSerializer serializer;

        private string authToken = string.Empty;
        private string localMemberId = string.Empty;
        private string activeRoomCode = string.Empty;
        private string activeRoomSessionId = string.Empty;
        private string activeReconnectSecret = string.Empty;
        private string activeEvidenceHoldId = string.Empty;
        private string activeHeldEvidenceId = string.Empty;
        private RoomStateSnapshotDto latestSnapshot;
        private float interpolatedRemainingSeconds;
        private int requestCounter;

        public string ServerUrl
        {
            get => serverUrl;
            set => serverUrl = string.IsNullOrWhiteSpace(value) ? "ws://127.0.0.1:7778" : value.Trim();
        }

        public bool IsConnected => transport != null && transport.IsConnected;
        public bool IsAuthenticated => IsConnected && !string.IsNullOrEmpty(authToken);
        public bool IsInRoom => !string.IsNullOrEmpty(activeRoomCode) && latestSnapshot != null;
        public string LocalMemberId => localMemberId;
        public string ActiveRoomCode => activeRoomCode;
        public string ActiveRoomSessionId => activeRoomSessionId;
        public string ActiveEvidenceHoldId => activeEvidenceHoldId;
        public string ActiveHeldEvidenceId => activeHeldEvidenceId;
        public RoomStateSnapshotDto LatestSnapshot => latestSnapshot;
        public int DisplayRemainingSeconds => Mathf.Max(0, Mathf.CeilToInt(interpolatedRemainingSeconds));
        public bool CanReconnect => !string.IsNullOrEmpty(activeRoomCode) && !string.IsNullOrEmpty(activeReconnectSecret);

        public event Action OnConnectedAndAuthenticated;
        public event Action<string> OnConnectionLost;
        public event Action<List<PublicRoomListingDto>> OnPublicRoomsReceived;
        public event Action<RoomJoinResultPayload> OnRoomJoinResult;
        public event Action<SelectCharacterResultPayload> OnSelectCharacterResult;
        public event Action<StartSessionResultPayload> OnStartSessionResult;
        public event Action<RoomStateSnapshotDto> OnRoomSnapshotUpdated;
        public event Action<AcquireEvidenceResultPayload> OnEvidenceAcquireResult;
        public event Action<ReleaseEvidenceResultPayload> OnEvidenceReleaseResult;
        public event Action<SubmitAnnotationResultPayload> OnAnnotationSubmitResult;
        public event Action<SessionTimeWarningPayload> OnSessionTimeWarning;
        public event Action<SessionExpiredPayload> OnSessionExpired;

        private string pendingHelloNickname = "Dedektif";

        private void Awake()
        {
            serializer = new UnityJsonWireSerializer();
            var ws = new CrossPlatformWebSocketTransport();
            AttachTransport(ws);
        }

        public void AttachTransport(INetworkClientTransport customTransport)
        {
            if (transport != null)
            {
                transport.OnConnected -= HandleTransportConnected;
                transport.OnDisconnected -= HandleTransportDisconnected;
                transport.OnRawMessageReceived -= HandleRawWireMessage;
                transport.Disconnect();
            }

            transport = customTransport;
            if (transport != null)
            {
                transport.OnConnected += HandleTransportConnected;
                transport.OnDisconnected += HandleTransportDisconnected;
                transport.OnRawMessageReceived += HandleRawWireMessage;
            }
        }

        private void Update()
        {
            transport?.Poll();

            if (latestSnapshot != null &&
                latestSnapshot.phase == RoomLifecyclePhase.InProgress &&
                latestSnapshot.durationSeconds > 0 &&
                interpolatedRemainingSeconds > 0f)
            {
                interpolatedRemainingSeconds = Mathf.Max(0f, interpolatedRemainingSeconds - Time.unscaledDeltaTime);
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            // Uygulama arka plandan döndüğünde sunucu saatiyle yeniden hizalanmak için eğer kopmuşsa otomatik reconnect dene
            if (!pauseStatus && !IsConnected && CanReconnect)
            {
                ConnectToServer(pendingHelloNickname);
            }
        }

        private void OnDestroy()
        {
            transport?.Disconnect();
        }

        public void ConnectToServer(string nickname)
        {
            pendingHelloNickname = string.IsNullOrWhiteSpace(nickname) ? "Dedektif" : nickname.Trim();
            transport?.Connect(serverUrl);
        }

        public void DisconnectFromServer()
        {
            transport?.Disconnect();
        }

        public void RequestPublicRooms(bool joinableOnly)
        {
            SendEnvelope("directory.list", new QueryPublicRoomsWirePayload { joinableOnly = joinableOnly });
        }

        public void RequestCreateRoom(bool isPublic, string plainPassword, int maxPlayers, string caseId, int durationSeconds, string preferredCharacterId)
        {
            SendEnvelope("room.create", new CreateRoomPayload
            {
                isPublic = isPublic,
                plainPassword = plainPassword,
                maxPlayers = maxPlayers,
                caseId = caseId,
                durationSeconds = durationSeconds,
                preferredCharacterId = preferredCharacterId
            });
        }

        public void RequestJoinRoom(string roomCode, string plainPassword, string preferredCharacterId)
        {
            SendEnvelope("room.join", new JoinRoomPayload
            {
                roomCode = roomCode,
                plainPassword = plainPassword,
                reconnectSecret = string.Empty,
                preferredCharacterId = preferredCharacterId
            });
        }

        public void RequestReconnectToActiveRoom(string preferredCharacterId)
        {
            if (!CanReconnect) return;
            SendEnvelope("room.join", new JoinRoomPayload
            {
                roomCode = activeRoomCode,
                plainPassword = string.Empty,
                reconnectSecret = activeReconnectSecret,
                preferredCharacterId = preferredCharacterId
            });
        }

        public void RequestSelectCharacter(string desiredCharacterId)
        {
            if (!IsInRoom) return;
            SendEnvelope("room.select_char", new SelectCharacterPayload
            {
                roomCode = activeRoomCode,
                desiredCharacterId = desiredCharacterId
            });
        }

        public void RequestSetReady(bool isReady)
        {
            if (!IsInRoom) return;
            SendEnvelope("room.ready", new SetReadyWirePayload
            {
                roomCode = activeRoomCode,
                isReady = isReady
            });
        }

        public void RequestStartSession()
        {
            if (!IsInRoom) return;
            SendEnvelope("room.start", new RoomCodeWirePayload
            {
                roomCode = activeRoomCode
            });
        }

        public void RequestLeaveRoomIntentional()
        {
            if (!string.IsNullOrEmpty(activeRoomCode) && IsConnected)
            {
                SendEnvelope("room.leave", new RoomCodeWirePayload
                {
                    roomCode = activeRoomCode,
                    intentional = true
                });
            }

            ClearActiveRoomState(clearReconnectSecret: true);
        }

        public void SendLocalPose(Vector3 worldPos, float yaw, int animState, string occupiedChairId)
        {
            if (!IsInRoom || !IsAuthenticated) return;
            SendEnvelope("player.pose", new PlayerPosePayload
            {
                roomCode = activeRoomCode,
                posX = worldPos.x,
                posY = worldPos.y,
                posZ = worldPos.z,
                yaw = yaw,
                animState = animState,
                occupiedChairId = occupiedChairId ?? string.Empty
            });
        }

        public void RequestAcquireEvidence(string evidenceId, Vector3 playerWorldPos, bool hasClearLineOfSight)
        {
            if (!IsInRoom || !IsAuthenticated) return;
            SendEnvelope("evidence.acquire", new AcquireEvidencePayload
            {
                roomCode = activeRoomCode,
                evidenceId = evidenceId,
                playerX = playerWorldPos.x,
                playerY = playerWorldPos.y,
                playerZ = playerWorldPos.z,
                hasClearLineOfSight = hasClearLineOfSight
            });
        }

        public void RequestReleaseEvidence(string evidenceId)
        {
            if (!IsInRoom || string.IsNullOrEmpty(evidenceId)) return;
            string holdToRelease = activeHeldEvidenceId == evidenceId ? activeEvidenceHoldId : string.Empty;

            if (activeHeldEvidenceId == evidenceId)
            {
                activeHeldEvidenceId = string.Empty;
                activeEvidenceHoldId = string.Empty;
            }

            if (IsAuthenticated && !string.IsNullOrEmpty(holdToRelease))
            {
                SendEnvelope("evidence.release", new ReleaseEvidencePayload
                {
                    roomCode = activeRoomCode,
                    evidenceId = evidenceId,
                    holdId = holdToRelease
                });
            }
        }

        public void SubmitAnnotationOperation(string evidenceId, AnnotationOperationRecord localOp)
        {
            if (!IsInRoom || !IsAuthenticated || localOp == null || string.IsNullOrEmpty(activeEvidenceHoldId)) return;

            var netOp = new NetAnnotationOpDto
            {
                operationId = localOp.operationId,
                opKind = (int)localOp.opKind,
                sessionId = activeRoomSessionId,
                caseVersion = localOp.caseVersion,
                evidenceId = evidenceId,
                pageId = localOp.pageId,
                targetStrokeId = localOp.targetStrokeId,
                authorId = localMemberId,
                tool = localOp.strokePayload != null ? (int)localOp.strokePayload.tool : 0,
                colorHex = localOp.strokePayload != null ? localOp.strokePayload.colorHex : "#1E2428",
                width = localOp.strokePayload != null ? localOp.strokePayload.width : 0.008f,
                noteText = localOp.strokePayload != null ? localOp.strokePayload.noteText : string.Empty
            };

            if (localOp.strokePayload != null && localOp.strokePayload.points != null)
            {
                for (int i = 0; i < localOp.strokePayload.points.Count; i++)
                {
                    netOp.points.Add(new NetNormalizedPointDto
                    {
                        x = localOp.strokePayload.points[i].x,
                        y = localOp.strokePayload.points[i].y
                    });
                }
            }

            SendEnvelope("annotation.submit", new SubmitAnnotationOpPayload
            {
                roomCode = activeRoomCode,
                evidenceId = evidenceId,
                holdId = activeEvidenceHoldId,
                operation = netOp
            });
        }

        private void HandleTransportConnected()
        {
            SendEnvelope("auth.hello", new AuthHelloPayload
            {
                clientDeviceId = SystemInfo.deviceUniqueIdentifier,
                nickname = pendingHelloNickname,
                existingAuthToken = authToken
            });
        }

        private void HandleTransportDisconnected(string reason)
        {
            // Geçici kopmada reconnectSecret saklanır ki 120 sn içinde aynı koltuk/karakterle geri girebilsin
            activeEvidenceHoldId = string.Empty;
            activeHeldEvidenceId = string.Empty;
            OnConnectionLost?.Invoke(reason);
        }

        private void HandleRawWireMessage(string rawJson)
        {
            if (string.IsNullOrEmpty(rawJson)) return;
            WireMessageEnvelope env;
            try
            {
                env = serializer.FromJson<WireMessageEnvelope>(rawJson);
            }
            catch
            {
                return;
            }

            if (env == null || string.IsNullOrEmpty(env.msgType)) return;

            switch (env.msgType)
            {
                case "auth.welcome":
                {
                    var res = serializer.FromJson<AuthWelcomePayload>(env.payloadJson);
                    if (res != null && res.success)
                    {
                        localMemberId = res.memberId;
                        authToken = res.authToken;
                        OnConnectedAndAuthenticated?.Invoke();

                        if (CanReconnect)
                        {
                            RequestReconnectToActiveRoom(string.Empty);
                        }
                    }
                    break;
                }

                case "directory.list.result":
                {
                    var res = serializer.FromJson<PublicRoomsResultWirePayload>(env.payloadJson);
                    OnPublicRoomsReceived?.Invoke(res != null && res.rooms != null ? res.rooms : new List<PublicRoomListingDto>());
                    break;
                }

                case "room.join.result":
                {
                    var res = serializer.FromJson<RoomJoinResultPayload>(env.payloadJson);
                    if (res != null && res.success)
                    {
                        activeRoomCode = res.roomCode;
                        activeRoomSessionId = res.roomSessionId;
                        if (!string.IsNullOrEmpty(res.reconnectSecret))
                        {
                            activeReconnectSecret = res.reconnectSecret;
                        }
                        ApplySnapshot(res.snapshot);
                    }
                    OnRoomJoinResult?.Invoke(res);
                    break;
                }

                case "room.select_char.result":
                {
                    var res = serializer.FromJson<SelectCharacterResultPayload>(env.payloadJson);
                    if (res != null && res.snapshot != null)
                    {
                        ApplySnapshot(res.snapshot);
                    }
                    OnSelectCharacterResult?.Invoke(res);
                    break;
                }

                case "room.start.result":
                {
                    var res = serializer.FromJson<StartSessionResultPayload>(env.payloadJson);
                    if (res != null && res.snapshot != null)
                    {
                        ApplySnapshot(res.snapshot);
                    }
                    OnStartSessionResult?.Invoke(res);
                    break;
                }

                case "room.snapshot":
                {
                    var snap = serializer.FromJson<RoomStateSnapshotDto>(env.payloadJson);
                    if (snap != null)
                    {
                        ApplySnapshot(snap);
                    }
                    break;
                }

                case "evidence.acquire.result":
                {
                    var res = serializer.FromJson<AcquireEvidenceResultPayload>(env.payloadJson);
                    if (res != null && res.success)
                    {
                        activeHeldEvidenceId = res.evidenceId;
                        activeEvidenceHoldId = res.holdId;
                    }
                    OnEvidenceAcquireResult?.Invoke(res);
                    break;
                }

                case "evidence.release.result":
                {
                    var res = serializer.FromJson<ReleaseEvidenceResultPayload>(env.payloadJson);
                    OnEvidenceReleaseResult?.Invoke(res);
                    break;
                }

                case "annotation.submit.result":
                {
                    var res = serializer.FromJson<SubmitAnnotationResultPayload>(env.payloadJson);
                    OnAnnotationSubmitResult?.Invoke(res);
                    break;
                }

                case "session.time_warning":
                {
                    var warn = serializer.FromJson<SessionTimeWarningPayload>(env.payloadJson);
                    if (warn != null) OnSessionTimeWarning?.Invoke(warn);
                    break;
                }

                case "session.expired":
                {
                    var exp = serializer.FromJson<SessionExpiredPayload>(env.payloadJson);
                    activeEvidenceHoldId = string.Empty;
                    activeHeldEvidenceId = string.Empty;
                    if (exp != null) OnSessionExpired?.Invoke(exp);
                    break;
                }
            }
        }

        private void ApplySnapshot(RoomStateSnapshotDto snap)
        {
            if (snap == null) return;
            latestSnapshot = snap;
            interpolatedRemainingSeconds = snap.remainingSeconds;
            OnRoomSnapshotUpdated?.Invoke(snap);
        }

        private void ClearActiveRoomState(bool clearReconnectSecret)
        {
            activeRoomCode = string.Empty;
            activeRoomSessionId = string.Empty;
            activeEvidenceHoldId = string.Empty;
            activeHeldEvidenceId = string.Empty;
            latestSnapshot = null;
            if (clearReconnectSecret)
            {
                activeReconnectSecret = string.Empty;
            }
        }

        private void SendEnvelope<T>(string msgType, T payload)
        {
            if (transport == null || !transport.IsConnected) return;
            requestCounter++;
            var env = new WireMessageEnvelope
            {
                msgType = msgType,
                requestId = "req_" + requestCounter,
                authToken = authToken,
                payloadJson = payload != null ? serializer.ToJson(payload) : "{}"
            };
            transport.SendRaw(serializer.ToJson(env));
        }
    }
}
