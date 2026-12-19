using System;
using System.Collections.Generic;

namespace VakaOdasi.Networking
{
    /// <summary>
    /// 4) Oyun Otoritesi (Authoritative Room & Session Server Engine):
    /// Kimlik doğrulama (SessionAuthAuthority) ve oda keşfinden (IRoomDirectoryAuthority) ayrılmış,
    /// thread-safe, bağımsız sunucu sürecinde çalışabilen otoriter oda, lobi, karakter, delil kilidi,
    /// ortak not günlüğü, kopma toleransı (15s belge / 120s koltuk) ve sunucu oturum sayacı motoru.
    /// </summary>
    public sealed class SessionAuthAuthority : ISessionAuthAuthority
    {
        private sealed class IdentityRecord
        {
            public string MemberId;
            public string AuthToken;
            public string Nickname;
        }

        private readonly object sync = new object();
        private readonly Dictionary<string, IdentityRecord> byToken = new Dictionary<string, IdentityRecord>();

        public AuthWelcomePayload Authenticate(AuthHelloPayload request, long serverNowUnixMs)
        {
            string nick = request != null && !string.IsNullOrWhiteSpace(request.nickname)
                ? request.nickname.Trim()
                : "Dedektif";
            if (nick.Length > 20) nick = nick.Substring(0, 20);

            lock (sync)
            {
                IdentityRecord existing;
                if (request != null && !string.IsNullOrEmpty(request.existingAuthToken) &&
                    byToken.TryGetValue(request.existingAuthToken, out existing))
                {
                    existing.Nickname = nick;
                    return new AuthWelcomePayload
                    {
                        success = true,
                        memberId = existing.MemberId,
                        authToken = existing.AuthToken,
                        serverUnixMs = serverNowUnixMs,
                        message = "Oturum kimliği doğrulandı."
                    };
                }

                string memberId = "mbr_" + PasswordSecurity.GenerateSecureToken(8);
                string token = "tok_" + PasswordSecurity.GenerateSecureToken(20);
                byToken[token] = new IdentityRecord
                {
                    MemberId = memberId,
                    AuthToken = token,
                    Nickname = nick
                };

                return new AuthWelcomePayload
                {
                    success = true,
                    memberId = memberId,
                    authToken = token,
                    serverUnixMs = serverNowUnixMs,
                    message = "Yeni oturum kimliği oluşturuldu."
                };
            }
        }

        public bool TryValidateToken(string authToken, out string memberId, out string nickname)
        {
            memberId = string.Empty;
            nickname = string.Empty;
            if (string.IsNullOrEmpty(authToken)) return false;

            lock (sync)
            {
                IdentityRecord rec;
                if (byToken.TryGetValue(authToken, out rec))
                {
                    memberId = rec.MemberId;
                    nickname = rec.Nickname;
                    return true;
                }
            }
            return false;
        }

        public void UpdateNickname(string authToken, string newNickname)
        {
            if (string.IsNullOrEmpty(authToken) || string.IsNullOrWhiteSpace(newNickname)) return;
            lock (sync)
            {
                IdentityRecord rec;
                if (byToken.TryGetValue(authToken, out rec))
                {
                    string trimmed = newNickname.Trim();
                    rec.Nickname = trimmed.Length > 20 ? trimmed.Substring(0, 20) : trimmed;
                }
            }
        }
    }

    public sealed class AuthoritativeRoomServerEngine : IRoomDirectoryAuthority
    {
        public const string GenericJoinErrorMessage = "Odaya katılınamadı. Giriş bilgilerini veya oda durumunu kontrol edin.";

        private static readonly string[] AllValidCharacterIds =
        {
            "det_f01", "det_f02", "det_f03", "det_f04", "det_f05", "det_f06",
            "det_m01", "det_m02", "det_m03", "det_m04", "det_m05", "det_m06"
        };

        private sealed class RateLimitBucket
        {
            public int FailedCount;
            public long LockedUntilUnixMs;
        }

        private sealed class MemberSlot
        {
            public string MemberId;
            public string Nickname;
            public string ReconnectSecret;
            public string CharacterId;
            public int SeatIndex;
            public bool IsReady;
            public bool IsConnected;
            public long DisconnectedAtUnixMs;
            public float PosX;
            public float PosY;
            public float PosZ;
            public float Yaw;
            public int AnimState;
            public string HeldEvidenceId = string.Empty;
            public string OccupiedChairId = string.Empty;
        }

        private sealed class EvidenceItemState
        {
            public string EvidenceId;
            public float HomeX;
            public float HomeY;
            public float HomeZ;
            public string HolderMemberId = string.Empty;
            public string HolderNickname = string.Empty;
            public string HoldId = string.Empty;
            public long HoldVersion;
            public long HolderDisconnectedAtUnixMs;
            public readonly List<NetAnnotationOpDto> AnnotationLog = new List<NetAnnotationOpDto>();
            public long LatestRevision;
        }

        private sealed class RoomInstance
        {
            public string RoomCode;
            public string RoomSessionId;
            public bool IsPublic;
            public string PasswordSalt;
            public string PasswordHash;
            public int MaxPlayers;
            public RoomLifecyclePhase Phase;
            public string ManagerMemberId;
            public CaseSessionDefinition CaseDef;
            public long StartAtUnixMs;
            public long ExpiresAtUnixMs;
            public bool Warned30Min;
            public bool Warned10Min;
            public bool Warned5Min;
            public readonly List<MemberSlot> Members = new List<MemberSlot>();
            public readonly Dictionary<string, EvidenceItemState> EvidenceById = new Dictionary<string, EvidenceItemState>();
        }

        private readonly object sync = new object();
        private readonly ServerSessionConfig config;
        private readonly ISessionAuthAuthority authAuthority;
        private readonly Dictionary<string, RoomInstance> roomsByCode = new Dictionary<string, RoomInstance>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, RateLimitBucket> rateLimitsByClientKey = new Dictionary<string, RateLimitBucket>();

        public event Action<string, RoomStateSnapshotDto> OnRoomStateBroadcast;
        public event Action<string, SessionTimeWarningPayload> OnRoomTimeWarning;
        public event Action<string, SessionExpiredPayload> OnRoomExpired;

        public ServerSessionConfig Config { get { return config; } }
        public ISessionAuthAuthority Auth { get { return authAuthority; } }

        public AuthoritativeRoomServerEngine(ServerSessionConfig serverConfig = null, ISessionAuthAuthority auth = null)
        {
            config = serverConfig ?? new ServerSessionConfig();
            authAuthority = auth ?? new SessionAuthAuthority();
        }

        /// <summary>
        /// Açık odalar listesi: Özel odalar (IsPublic == false), süresi dolmuş (Expired) veya kapanmış odalar asla listelenmez.
        /// Şifre veya hash verisi hiçbir zaman dışarı çıkmaz.
        /// </summary>
        public List<PublicRoomListingDto> QueryPublicRooms(bool joinableOnly)
        {
            var list = new List<PublicRoomListingDto>();
            lock (sync)
            {
                foreach (RoomInstance room in roomsByCode.Values)
                {
                    if (!room.IsPublic) continue;
                    if (room.Phase == RoomLifecyclePhase.Expired || room.Phase == RoomLifecyclePhase.Closed) continue;

                    int connectedOrReserved = room.Members.Count;
                    bool canJoin = room.Phase == RoomLifecyclePhase.Lobby && connectedOrReserved < room.MaxPlayers;
                    if (joinableOnly && !canJoin) continue;

                    string status = room.Phase == RoomLifecyclePhase.InProgress
                        ? "Soruşturmada"
                        : (connectedOrReserved >= room.MaxPlayers ? "Dolu" : "Bekleme Odası");

                    list.Add(new PublicRoomListingDto
                    {
                        roomCode = room.RoomCode,
                        caseTitle = room.CaseDef.displayTitle,
                        language = room.CaseDef.language,
                        currentPlayers = connectedOrReserved,
                        maxPlayers = room.MaxPlayers,
                        statusLabel = status,
                        isJoinable = canJoin
                    });
                }
            }
            return list;
        }

        public RoomJoinResultPayload CreateRoom(string authToken, CreateRoomPayload req, long serverNowUnixMs)
        {
            string memberId;
            string nickname;
            if (!authAuthority.TryValidateToken(authToken, out memberId, out nickname))
            {
                return FailJoin("Oturum kimliği doğrulanamadı.");
            }

            if (req == null) return FailJoin(GenericJoinErrorMessage);
            if (!req.isPublic && string.IsNullOrWhiteSpace(req.plainPassword))
            {
                return FailJoin("Özel oda için şifre belirlenmelidir.");
            }

            lock (sync)
            {
                string code = GenerateUniqueRoomCodeLocked();
                int cap = Math.Max(2, Math.Min(config.MaxPlayersPerRoom, req.maxPlayers <= 0 ? config.MaxPlayersPerRoom : req.maxPlayers));
                int duration = req.durationSeconds < 0 ? config.DefaultCaseDurationSeconds : req.durationSeconds;

                string salt = string.Empty;
                string hash = string.Empty;
                if (!req.isPublic)
                {
                    PasswordSecurity.CreateSaltedHash(req.plainPassword, out salt, out hash);
                }

                var room = new RoomInstance
                {
                    RoomCode = code,
                    RoomSessionId = "sess_" + PasswordSecurity.GenerateSecureToken(10),
                    IsPublic = req.isPublic,
                    PasswordSalt = salt,
                    PasswordHash = hash,
                    MaxPlayers = cap,
                    Phase = RoomLifecyclePhase.Lobby,
                    ManagerMemberId = memberId,
                    CaseDef = new CaseSessionDefinition
                    {
                        caseId = string.IsNullOrWhiteSpace(req.caseId) ? "stage3_protocol_check" : req.caseId.Trim(),
                        displayTitle = duration == 0 ? "Serbest Büro Keşfi" : "Soruşturma Oturumu (Aşama 3)",
                        caseVersion = "stage3-v1",
                        language = "TR",
                        durationSeconds = duration,
                        revealSolutionOnExpire = false
                    }
                };

                RegisterDefaultOfficeEvidenceLocked(room);

                string assignedChar = PickAvailableCharacterLocked(room, req.preferredCharacterId);
                string reconnectSecret = "rec_" + PasswordSecurity.GenerateSecureToken(16);

                var founder = new MemberSlot
                {
                    MemberId = memberId,
                    Nickname = nickname,
                    ReconnectSecret = reconnectSecret,
                    CharacterId = assignedChar,
                    SeatIndex = 0,
                    IsReady = false,
                    IsConnected = true,
                    PosX = 0f,
                    PosY = 0f,
                    PosZ = -2.1f
                };
                room.Members.Add(founder);
                roomsByCode[code] = room;

                RoomStateSnapshotDto snap = BuildSnapshotLocked(room, serverNowUnixMs);
                return new RoomJoinResultPayload
                {
                    success = true,
                    roomCode = code,
                    roomSessionId = room.RoomSessionId,
                    reconnectSecret = reconnectSecret,
                    assignedCharacterId = assignedChar,
                    assignedSeatIndex = 0,
                    genericErrorMessage = string.Empty,
                    snapshot = snap
                };
            }
        }

        public RoomJoinResultPayload JoinRoom(string authToken, string rateLimitClientKey, JoinRoomPayload req, long serverNowUnixMs)
        {
            string memberId;
            string nickname;
            if (!authAuthority.TryValidateToken(authToken, out memberId, out nickname))
            {
                return FailJoin(GenericJoinErrorMessage);
            }

            if (req == null || string.IsNullOrWhiteSpace(req.roomCode))
            {
                return FailJoin(GenericJoinErrorMessage);
            }

            string rlKey = string.IsNullOrWhiteSpace(rateLimitClientKey) ? memberId : rateLimitClientKey;
            string code = req.roomCode.Trim().ToUpperInvariant();

            lock (sync)
            {
                if (IsRateLimitedLocked(rlKey, serverNowUnixMs))
                {
                    return FailJoin(GenericJoinErrorMessage);
                }

                RoomInstance room;
                if (!roomsByCode.TryGetValue(code, out room) ||
                    room.Phase == RoomLifecyclePhase.Expired ||
                    room.Phase == RoomLifecyclePhase.Closed)
                {
                    RecordFailedJoinAttemptLocked(rlKey, serverNowUnixMs);
                    return FailJoin(GenericJoinErrorMessage);
                }

                // 1. Mevcut üyenin yeniden girişi (reconnectSecret doğrulaması — oda kodu tek başına yetki değildir!)
                MemberSlot existingSlot = FindMemberLocked(room, memberId);
                if (existingSlot != null)
                {
                    if (string.IsNullOrEmpty(req.reconnectSecret) ||
                        !string.Equals(existingSlot.ReconnectSecret, req.reconnectSecret, StringComparison.Ordinal))
                    {
                        RecordFailedJoinAttemptLocked(rlKey, serverNowUnixMs);
                        return FailJoin(GenericJoinErrorMessage);
                    }

                    existingSlot.IsConnected = true;
                    existingSlot.DisconnectedAtUnixMs = 0;
                    existingSlot.Nickname = nickname;

                    // Elinde hala düşmemiş belge varsa kopma sayacını temizle
                    EvidenceItemState heldEv;
                    if (!string.IsNullOrEmpty(existingSlot.HeldEvidenceId) &&
                        room.EvidenceById.TryGetValue(existingSlot.HeldEvidenceId, out heldEv) &&
                        heldEv.HolderMemberId == memberId)
                    {
                        heldEv.HolderDisconnectedAtUnixMs = 0;
                    }

                    ResetRateLimitLocked(rlKey);
                    RoomStateSnapshotDto recSnap = BuildSnapshotLocked(room, serverNowUnixMs);
                    if (OnRoomStateBroadcast != null) OnRoomStateBroadcast(room.RoomCode, recSnap);

                    return new RoomJoinResultPayload
                    {
                        success = true,
                        roomCode = room.RoomCode,
                        roomSessionId = room.RoomSessionId,
                        reconnectSecret = existingSlot.ReconnectSecret,
                        assignedCharacterId = existingSlot.CharacterId,
                        assignedSeatIndex = existingSlot.SeatIndex,
                        snapshot = recSnap
                    };
                }

                // 2. Oyun başladıktan sonra varsayılan olarak yeni katılımcı alınmaz!
                if (room.Phase != RoomLifecyclePhase.Lobby)
                {
                    RecordFailedJoinAttemptLocked(rlKey, serverNowUnixMs);
                    return FailJoin(GenericJoinErrorMessage);
                }

                // 3. Kapasite kontrolü (en fazla 6 oyuncu; 7. katılım reddedilir)
                if (room.Members.Count >= room.MaxPlayers)
                {
                    return FailJoin(GenericJoinErrorMessage);
                }

                // 4. Özel oda şifre doğrulaması (sabit zamanlı salted PBKDF2 doğrulaması)
                if (!room.IsPublic)
                {
                    if (!PasswordSecurity.VerifyPassword(req.plainPassword, room.PasswordSalt, room.PasswordHash))
                    {
                        RecordFailedJoinAttemptLocked(rlKey, serverNowUnixMs);
                        return FailJoin(GenericJoinErrorMessage);
                    }
                }

                ResetRateLimitLocked(rlKey);

                int seatIdx = AllocateLowestFreeSeatLocked(room);
                string assignedChar = PickAvailableCharacterLocked(room, req.preferredCharacterId);
                string reconnectSecret = "rec_" + PasswordSecurity.GenerateSecureToken(16);

                var slot = new MemberSlot
                {
                    MemberId = memberId,
                    Nickname = nickname,
                    ReconnectSecret = reconnectSecret,
                    CharacterId = assignedChar,
                    SeatIndex = seatIdx,
                    IsReady = false,
                    IsConnected = true,
                    PosX = -1.2f + (seatIdx % 3) * 1.2f,
                    PosY = 0f,
                    PosZ = seatIdx < 3 ? -2.1f : 2.1f
                };
                room.Members.Add(slot);

                // 1. Önce kopma sayacı eklenmiş birkaç satırı da kontrol et
                RoomStateSnapshotDto snap = BuildSnapshotLocked(room, serverNowUnixMs);
                if (OnRoomStateBroadcast != null) OnRoomStateBroadcast(room.RoomCode, snap);

                return new RoomJoinResultPayload
                {
                    success = true,
                    roomCode = room.RoomCode,
                    roomSessionId = room.RoomSessionId,
                    reconnectSecret = reconnectSecret,
                    assignedCharacterId = assignedChar,
                    assignedSeatIndex = seatIdx,
                    snapshot = snap
                };
            }
        }

        /// <summary>
        /// Bekleme odasında atomik karakter seçimi:
        /// Aynı karaktere eşzamanlı gelen iki istekten biri kazanır; kaybedenin eski seçimi korunur ve güncel liste döner.
        /// </summary>
        public SelectCharacterResultPayload SelectCharacter(string authToken, SelectCharacterPayload req, long serverNowUnixMs)
        {
            string memberId;
            string ignoredNick;
            if (!authAuthority.TryValidateToken(authToken, out memberId, out ignoredNick))
            {
                return new SelectCharacterResultPayload { success = false, message = "Yetkisiz istek." };
            }

            if (req == null || string.IsNullOrWhiteSpace(req.roomCode) || string.IsNullOrWhiteSpace(req.desiredCharacterId))
            {
                return new SelectCharacterResultPayload { success = false, message = "Geçersiz karakter seçimi." };
            }

            lock (sync)
            {
                RoomInstance room;
                if (!roomsByCode.TryGetValue(req.roomCode.Trim().ToUpperInvariant(), out room))
                {
                    return new SelectCharacterResultPayload { success = false, message = "Oda bulunamadı." };
                }

                MemberSlot caller = FindMemberLocked(room, memberId);
                if (caller == null)
                {
                    return new SelectCharacterResultPayload { success = false, message = "Oda üyesi değilsiniz." };
                }

                if (room.Phase != RoomLifecyclePhase.Lobby)
                {
                    return new SelectCharacterResultPayload
                    {
                        success = false,
                        committedCharacterId = caller.CharacterId,
                        message = "Oyun başladıktan sonra karakter değiştirilemez.",
                        snapshot = BuildSnapshotLocked(room, serverNowUnixMs)
                    };
                }

                string desired = req.desiredCharacterId.Trim();
                if (!IsValidCharacterId(desired))
                {
                    return new SelectCharacterResultPayload
                    {
                        success = false,
                        committedCharacterId = caller.CharacterId,
                        message = "Tanımsız karakter kimliği.",
                        snapshot = BuildSnapshotLocked(room, serverNowUnixMs)
                    };
                }

                // Başka bir üyeye ayrılmış mı kontrol et
                for (int i = 0; i < room.Members.Count; i++)
                {
                    MemberSlot other = room.Members[i];
                    if (other.MemberId != memberId && string.Equals(other.CharacterId, desired, StringComparison.Ordinal))
                    {
                        // Yeni talep başarısız -> eski seçim (caller.CharacterId) korunur!
                        return new SelectCharacterResultPayload
                        {
                            success = false,
                            committedCharacterId = caller.CharacterId,
                            message = "Seçildi: " + other.Nickname,
                            snapshot = BuildSnapshotLocked(room, serverNowUnixMs)
                        };
                    }
                }

                caller.CharacterId = desired;
                // 1. Önce kopma sayacı eklenmiş birkaç satırı da kontrol et
                RoomStateSnapshotDto snap = BuildSnapshotLocked(room, serverNowUnixMs);
                if (OnRoomStateBroadcast != null) OnRoomStateBroadcast(room.RoomCode, snap);

                return new SelectCharacterResultPayload
                {
                    success = true,
                    committedCharacterId = caller.CharacterId,
                    message = "Karakter seçimi onaylandı.",
                    snapshot = snap
                };
            }
        }

        public RoomStateSnapshotDto SetReady(string authToken, string roomCode, bool isReady, long serverNowUnixMs)
        {
            string memberId;
            string ignoredNick;
            if (!authAuthority.TryValidateToken(authToken, out memberId, out ignoredNick)) return null;
            if (string.IsNullOrWhiteSpace(roomCode)) return null;

            lock (sync)
            {
                RoomInstance room;
                if (!roomsByCode.TryGetValue(roomCode.Trim().ToUpperInvariant(), out room)) return null;
                if (room.Phase != RoomLifecyclePhase.Lobby) return BuildSnapshotLocked(room, serverNowUnixMs);

                MemberSlot caller = FindMemberLocked(room, memberId);
                if (caller == null) return null;

                caller.IsReady = isReady;
                RoomStateSnapshotDto snap = BuildSnapshotLocked(room, serverNowUnixMs);
                if (OnRoomStateBroadcast != null) OnRoomStateBroadcast(room.RoomCode, snap);
                return snap;
            }
        }

        public StartSessionResultPayload StartSession(string authToken, string roomCode, long serverNowUnixMs)
        {
            string memberId;
            string ignoredNick;
            if (!authAuthority.TryValidateToken(authToken, out memberId, out ignoredNick))
            {
                return new StartSessionResultPayload { success = false, message = "Yetkisiz istek." };
            }

            if (string.IsNullOrWhiteSpace(roomCode))
            {
                return new StartSessionResultPayload { success = false, message = "Geçersiz oda." };
            }

            lock (sync)
            {
                RoomInstance room;
                if (!roomsByCode.TryGetValue(roomCode.Trim().ToUpperInvariant(), out room))
                {
                    return new StartSessionResultPayload { success = false, message = "Oda bulunamadı." };
                }

                // İkinci kez gelen başlatma isteğini işleme!
                if (room.Phase != RoomLifecyclePhase.Lobby)
                {
                    return new StartSessionResultPayload
                    {
                        success = false,
                        message = "Oturum zaten başlatılmış veya kapanmış.",
                        snapshot = BuildSnapshotLocked(room, serverNowUnixMs)
                    };
                }

                if (room.ManagerMemberId != memberId)
                {
                    return new StartSessionResultPayload
                    {
                        success = false,
                        message = "Yalnızca oda yöneticisi soruşturmayı başlatabilir.",
                        snapshot = BuildSnapshotLocked(room, serverNowUnixMs)
                    };
                }

                if (room.Members.Count == 0)
                {
                    return new StartSessionResultPayload { success = false, message = "Odada oyuncu yok." };
                }

                for (int i = 0; i < room.Members.Count; i++)
                {
                    if (!room.Members[i].IsConnected || !room.Members[i].IsReady)
                    {
                        return new StartSessionResultPayload
                        {
                            success = false,
                            message = "Tüm oyuncular hazır olmadan başlatılamaz.",
                            snapshot = BuildSnapshotLocked(room, serverNowUnixMs)
                        };
                    }
                }

                room.Phase = RoomLifecyclePhase.InProgress;
                room.StartAtUnixMs = serverNowUnixMs;
                room.ExpiresAtUnixMs = room.CaseDef.durationSeconds > 0
                    ? serverNowUnixMs + (long)room.CaseDef.durationSeconds * 1000L
                    : 0L;

                // 1. Önce kopma sayacı eklenmiş birkaç satırı da kontrol et
                RoomStateSnapshotDto snap = BuildSnapshotLocked(room, serverNowUnixMs);
                if (OnRoomStateBroadcast != null) OnRoomStateBroadcast(room.RoomCode, snap);

                return new StartSessionResultPayload
                {
                    success = true,
                    message = "Soruşturma başlatıldı.",
                    snapshot = snap
                };
            }
        }

        public bool UpdatePlayerPose(string authToken, PlayerPosePayload pose, long serverNowUnixMs)
        {
            string memberId;
            string ignoredNick;
            if (pose == null || !authAuthority.TryValidateToken(authToken, out memberId, out ignoredNick)) return false;

            lock (sync)
            {
                RoomInstance room;
                if (!roomsByCode.TryGetValue((pose.roomCode ?? string.Empty).Trim().ToUpperInvariant(), out room)) return false;
                if (room.Phase == RoomLifecyclePhase.Expired || room.Phase == RoomLifecyclePhase.Closed) return false;

                MemberSlot slot = FindMemberLocked(room, memberId);
                if (slot == null || !slot.IsConnected) return false;

                // Oda sınırları içinde kıstır (-3.85..3.85, -2.85..2.85)
                slot.PosX = Clamp(pose.posX, -3.85f, 3.85f);
                slot.PosY = Clamp(pose.posY, 0f, 1.5f);
                slot.PosZ = Clamp(pose.posZ, -2.85f, 2.85f);
                slot.Yaw = pose.yaw;
                slot.AnimState = pose.animState;
                slot.OccupiedChairId = pose.occupiedChairId ?? string.Empty;
                return true;
            }
        }

        public AcquireEvidenceResultPayload AcquireEvidence(string authToken, AcquireEvidencePayload req, long serverNowUnixMs)
        {
            string memberId;
            string ignoredNick;
            if (req == null || !authAuthority.TryValidateToken(authToken, out memberId, out ignoredNick))
            {
                return new AcquireEvidenceResultPayload { success = false, message = "Yetkisiz istek." };
            }

            lock (sync)
            {
                RoomInstance room;
                if (!roomsByCode.TryGetValue((req.roomCode ?? string.Empty).Trim().ToUpperInvariant(), out room))
                {
                    return new AcquireEvidenceResultPayload { success = false, message = "Oda bulunamadı." };
                }

                CheckExpirationLocked(room, serverNowUnixMs);
                if (room.Phase != RoomLifecyclePhase.InProgress)
                {
                    return new AcquireEvidenceResultPayload
                    {
                        success = false,
                        evidenceId = req.evidenceId,
                        message = room.Phase == RoomLifecyclePhase.Expired ? "Dosya düştü. Yeni işlem yapılamaz." : "Oturum aktif değil."
                    };
                }

                MemberSlot caller = FindMemberLocked(room, memberId);
                if (caller == null || !caller.IsConnected)
                {
                    return new AcquireEvidenceResultPayload { success = false, evidenceId = req.evidenceId, message = "Aktif oda üyesi değilsiniz." };
                }

                EvidenceItemState ev;
                if (!room.EvidenceById.TryGetValue(req.evidenceId ?? string.Empty, out ev))
                {
                    return new AcquireEvidenceResultPayload { success = false, evidenceId = req.evidenceId, message = "Belge bulunamadı." };
                }

                if (!req.hasClearLineOfSight)
                {
                    return new AcquireEvidenceResultPayload { success = false, evidenceId = req.evidenceId, message = "Belge görüş hattında değil." };
                }

                float dx = req.playerX - ev.HomeX;
                float dy = req.playerY - ev.HomeY;
                float dz = req.playerZ - ev.HomeZ;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (dist > config.MaxEvidenceInteractDistance)
                {
                    return new AcquireEvidenceResultPayload { success = false, evidenceId = req.evidenceId, message = "Belgeye çok uzaksınız." };
                }

                // Oyuncu zaten başka bir belge tutuyor mu? (Oyuncu başına en fazla 1 aktif tutma)
                if (!string.IsNullOrEmpty(caller.HeldEvidenceId) && caller.HeldEvidenceId != ev.EvidenceId)
                {
                    return new AcquireEvidenceResultPayload
                    {
                        success = false,
                        evidenceId = req.evidenceId,
                        message = "Elinizde zaten başka bir belge var."
                    };
                }

                // Belge başka bir oyuncuda mı? (Belge başına en fazla 1 aktif tutma)
                if (!string.IsNullOrEmpty(ev.HolderMemberId) && ev.HolderMemberId != memberId)
                {
                    return new AcquireEvidenceResultPayload
                    {
                        success = false,
                        evidenceId = ev.EvidenceId,
                        currentHolderNickname = ev.HolderNickname,
                        message = "Bu belgeyi " + ev.HolderNickname + " inceliyor"
                    };
                }

                // Zaten kendisindeyse mevcut holdId'yi koru
                if (ev.HolderMemberId == memberId && !string.IsNullOrEmpty(ev.HoldId))
                {
                    return new AcquireEvidenceResultPayload
                    {
                        success = true,
                        evidenceId = ev.EvidenceId,
                        holdId = ev.HoldId,
                        holdVersion = ev.HoldVersion,
                        currentHolderNickname = caller.Nickname,
                        message = "Belge zaten elinizde.",
                        annotationHistory = new List<NetAnnotationOpDto>(ev.AnnotationLog)
                    };
                }

                ev.HoldVersion++;
                ev.HoldId = "hold_" + ev.HoldVersion + "_" + PasswordSecurity.GenerateSecureToken(6);
                ev.HolderMemberId = memberId;
                ev.HolderNickname = caller.Nickname;
                ev.HolderDisconnectedAtUnixMs = 0;
                caller.HeldEvidenceId = ev.EvidenceId;

                RoomStateSnapshotDto snap = BuildSnapshotLocked(room, serverNowUnixMs);
                if (OnRoomStateBroadcast != null) OnRoomStateBroadcast(room.RoomCode, snap);

                return new AcquireEvidenceResultPayload
                {
                    success = true,
                    evidenceId = ev.EvidenceId,
                    holdId = ev.HoldId,
                    holdVersion = ev.HoldVersion,
                    currentHolderNickname = caller.Nickname,
                    message = "Belge alındı.",
                    annotationHistory = new List<NetAnnotationOpDto>(ev.AnnotationLog)
                };
            }
        }

        public ReleaseEvidenceResultPayload ReleaseEvidence(string authToken, ReleaseEvidencePayload req, long serverNowUnixMs)
        {
            string memberId;
            string ignoredNick;
            if (req == null || !authAuthority.TryValidateToken(authToken, out memberId, out ignoredNick))
            {
                return new ReleaseEvidenceResultPayload { released = false, message = "Yetkisiz istek." };
            }

            lock (sync)
            {
                RoomInstance room;
                if (!roomsByCode.TryGetValue((req.roomCode ?? string.Empty).Trim().ToUpperInvariant(), out room))
                {
                    return new ReleaseEvidenceResultPayload { released = false, message = "Oda bulunamadı." };
                }

                EvidenceItemState ev;
                if (!room.EvidenceById.TryGetValue(req.evidenceId ?? string.Empty, out ev))
                {
                    return new ReleaseEvidenceResultPayload { released = false, message = "Belge bulunamadı." };
                }

                // Eski/gecikmiş holdId koruması: yeni sahibin belgesini düşürme!
                if (string.IsNullOrEmpty(ev.HoldId) ||
                    !string.Equals(ev.HoldId, req.holdId, StringComparison.Ordinal) ||
                    !string.Equals(ev.HolderMemberId, memberId, StringComparison.Ordinal))
                {
                    return new ReleaseEvidenceResultPayload
                    {
                        released = false,
                        ignoredStaleHoldId = true,
                        message = "Eski veya geçersiz tutma kimliği yoksayıldı."
                    };
                }

                ClearEvidenceLockLocked(room, ev);
                RoomStateSnapshotDto snap = BuildSnapshotLocked(room, serverNowUnixMs);
                if (OnRoomStateBroadcast != null) OnRoomStateBroadcast(room.RoomCode, snap);

                return new ReleaseEvidenceResultPayload
                {
                    released = true,
                    ignoredStaleHoldId = false,
                    message = "Belge güvenli yerine bırakıldı."
                };
            }
        }

        public SubmitAnnotationResultPayload SubmitAnnotationOp(string authToken, SubmitAnnotationOpPayload req, long serverNowUnixMs)
        {
            string memberId;
            string nickname;
            if (req == null || req.operation == null || !authAuthority.TryValidateToken(authToken, out memberId, out nickname))
            {
                return new SubmitAnnotationResultPayload { accepted = false, reason = "Yetkisiz istek." };
            }

            lock (sync)
            {
                RoomInstance room;
                if (!roomsByCode.TryGetValue((req.roomCode ?? string.Empty).Trim().ToUpperInvariant(), out room))
                {
                    return new SubmitAnnotationResultPayload { accepted = false, reason = "Oda bulunamadı." };
                }

                CheckExpirationLocked(room, serverNowUnixMs);
                if (room.Phase != RoomLifecyclePhase.InProgress)
                {
                    return new SubmitAnnotationResultPayload { accepted = false, operationId = req.operation.operationId, reason = "Dosya düştü veya oturum aktif değil." };
                }

                EvidenceItemState ev;
                if (!room.EvidenceById.TryGetValue(req.evidenceId ?? string.Empty, out ev))
                {
                    return new SubmitAnnotationResultPayload { accepted = false, operationId = req.operation.operationId, reason = "Belge bulunamadı." };
                }

                // Eski sahiplikten gelen yazmayı sessizce uygulama!
                if (ev.HolderMemberId != memberId || !string.Equals(ev.HoldId, req.holdId, StringComparison.Ordinal))
                {
                    return new SubmitAnnotationResultPayload
                    {
                        accepted = false,
                        operationId = req.operation.operationId,
                        reason = "Eski veya geçersiz belge sahipliği reddedildi."
                    };
                }

                // Silme işlemiyse yalnızca ilgili çizimin kendi yazarı silebilir
                if (req.operation.opKind == 1 && !string.IsNullOrEmpty(req.operation.targetStrokeId))
                {
                    string strokeAuthor = FindStrokeAuthorLocked(ev, req.operation.targetStrokeId);
                    if (!string.IsNullOrEmpty(strokeAuthor) && !string.Equals(strokeAuthor, memberId, StringComparison.Ordinal))
                    {
                        return new SubmitAnnotationResultPayload
                        {
                            accepted = false,
                            operationId = req.operation.operationId,
                            reason = "Yalnızca notun kendi yazarı silebilir."
                        };
                    }
                }

                ev.LatestRevision++;
                req.operation.authorId = memberId;
                req.operation.authorName = nickname;
                req.operation.sessionId = room.RoomSessionId;
                req.operation.revision = ev.LatestRevision;
                ev.AnnotationLog.Add(req.operation);

                return new SubmitAnnotationResultPayload
                {
                    accepted = true,
                    operationId = req.operation.operationId,
                    assignedRevision = ev.LatestRevision,
                    reason = "Onaylandı."
                };
            }
        }

        /// <summary>
        /// Bağlantı kopması veya bilinçli ayrılma:
        /// - Bilinçli ayrılmada (intentional == true): belge, koltuk ve karakter DERHAL serbest bırakılır!
        /// - Kopmada (intentional == false): belge 15 sn (DocumentDropGraceSeconds), koltuk/karakter 120 sn (SeatReconnectGraceSeconds) korunur.
        /// - Ayrılan/kopan oda yöneticisiyse yönetim kalan uygun bağlı oyuncuya aktarılır; oturum saati sıfırlanmaz.
        /// </summary>
        public void HandleMemberLeaveOrDisconnect(string memberId, string roomCode, bool intentional, long serverNowUnixMs)
        {
            if (string.IsNullOrEmpty(memberId)) return;

            lock (sync)
            {
                if (!string.IsNullOrEmpty(roomCode))
                {
                    RoomInstance room;
                    if (roomsByCode.TryGetValue(roomCode.Trim().ToUpperInvariant(), out room))
                    {
                        ProcessDisconnectOnRoomLocked(room, memberId, intentional, serverNowUnixMs);
                    }
                    return;
                }

                foreach (RoomInstance room in roomsByCode.Values)
                {
                    if (FindMemberLocked(room, memberId) != null)
                    {
                        ProcessDisconnectOnRoomLocked(room, memberId, intentional, serverNowUnixMs);
                    }
                }
            }
        }

        /// <summary>
        /// Sunucu periyodik zamanlayıcı adımı (ör. 200ms'de bir):
        /// - 15 sn kopma toleransı dolan belgeleri güvenli yerine döndürür.
        /// - 120 sn yeniden bağlanma süresi dolan oyuncu koltuk/karakterlerini serbest bırakır.
        /// - 30, 10 ve 5 dakika kala sessiz uyarı üretir.
        /// - Süre dolduğunda odayı "Dosya düştü" (Expired) durumuna kilitler, kilitleri kapatır ve listeden çıkarır.
        /// </summary>
        public void TickServer(long serverNowUnixMs)
        {
            lock (sync)
            {
                foreach (RoomInstance room in roomsByCode.Values)
                {
                    if (room.Phase == RoomLifecyclePhase.Closed || room.Phase == RoomLifecyclePhase.Expired)
                    {
                        continue;
                    }

                    bool stateDirty = false;

                    // 1. Kopan oyuncuların elindeki belgeler için kısa tolerans (varsayılan 15s)
                    long docGraceMs = (long)(config.DocumentDropGraceSeconds * 1000.0);
                    foreach (EvidenceItemState ev in room.EvidenceById.Values)
                    {
                        if (!string.IsNullOrEmpty(ev.HolderMemberId) && ev.HolderDisconnectedAtUnixMs > 0)
                        {
                            if (serverNowUnixMs - ev.HolderDisconnectedAtUnixMs >= docGraceMs)
                            {
                                ClearEvidenceLockLocked(room, ev);
                                stateDirty = true;
                            }
                        }
                    }

                    // 2. Kopan oyuncuların koltuk ve karakter rezervasyonu için uzun tolerans (varsayılan 120s)
                    long seatGraceMs = (long)(config.SeatReconnectGraceSeconds * 1000.0);
                    for (int i = room.Members.Count - 1; i >= 0; i--)
                    {
                        MemberSlot m = room.Members[i];
                        if (!m.IsConnected && m.DisconnectedAtUnixMs > 0 &&
                            (serverNowUnixMs - m.DisconnectedAtUnixMs >= seatGraceMs))
                        {
                            RemoveMemberCompletelyLocked(room, m, serverNowUnixMs);
                            stateDirty = true;
                        }
                    }

                    // 3. Oturum süresi ve 30 / 10 / 5 dakika sessiz uyarıları + "Dosya düştü"
                    if (room.Phase == RoomLifecyclePhase.InProgress && room.ExpiresAtUnixMs > 0)
                    {
                        long remMs = room.ExpiresAtUnixMs - serverNowUnixMs;
                        if (remMs <= 0)
                        {
                            CheckExpirationLocked(room, serverNowUnixMs);
                            continue;
                        }

                        int remSec = (int)Math.Ceiling(remMs / 1000.0);
                        if (!room.Warned30Min && room.CaseDef.durationSeconds > 1800 && remSec <= 1800)
                        {
                            room.Warned30Min = true;
                            if (OnRoomTimeWarning != null) OnRoomTimeWarning(room.RoomCode, new SessionTimeWarningPayload
                            {
                                roomCode = room.RoomCode,
                                minutesRemaining = 30,
                                silentNotice = "Soruşturma süresinin bitmesine 30 dakika kaldı."
                            });
                        }
                        if (!room.Warned10Min && room.CaseDef.durationSeconds > 600 && remSec <= 600)
                        {
                            room.Warned10Min = true;
                            if (OnRoomTimeWarning != null) OnRoomTimeWarning(room.RoomCode, new SessionTimeWarningPayload
                            {
                                roomCode = room.RoomCode,
                                minutesRemaining = 10,
                                silentNotice = "Soruşturma süresinin bitmesine 10 dakika kaldı."
                            });
                        }
                        if (!room.Warned5Min && room.CaseDef.durationSeconds > 300 && remSec <= 300)
                        {
                            room.Warned5Min = true;
                            if (OnRoomTimeWarning != null) OnRoomTimeWarning(room.RoomCode, new SessionTimeWarningPayload
                            {
                                roomCode = room.RoomCode,
                                minutesRemaining = 5,
                                silentNotice = "Soruşturma süresinin bitmesine 5 dakika kaldı."
                            });
                        }
                    }

                    if (stateDirty && room.Phase != RoomLifecyclePhase.Closed)
                    {
                        if (OnRoomStateBroadcast != null) OnRoomStateBroadcast(room.RoomCode, BuildSnapshotLocked(room, serverNowUnixMs));
                    }
                }
            }
        }

        public RoomStateSnapshotDto GetRoomSnapshot(string authToken, string roomCode, long serverNowUnixMs)
        {
            string memberId;
            string ignoredNick;
            if (!authAuthority.TryValidateToken(authToken, out memberId, out ignoredNick)) return null;
            lock (sync)
            {
                RoomInstance room;
                if (!roomsByCode.TryGetValue((roomCode ?? string.Empty).Trim().ToUpperInvariant(), out room)) return null;
                if (FindMemberLocked(room, memberId) == null) return null;
                return BuildSnapshotLocked(room, serverNowUnixMs);
            }
        }

        private void CheckExpirationLocked(RoomInstance room, long serverNowUnixMs)
        {
            if (room.Phase != RoomLifecyclePhase.InProgress || room.ExpiresAtUnixMs <= 0) return;
            if (serverNowUnixMs < room.ExpiresAtUnixMs) return;

            room.Phase = RoomLifecyclePhase.Expired;
            // Tüm aktif delil kilitlerini kapat / güvenli yerine döndür
            foreach (EvidenceItemState ev in room.EvidenceById.Values)
            {
                ClearEvidenceLockLocked(room, ev);
            }

            RoomStateSnapshotDto snap = BuildSnapshotLocked(room, serverNowUnixMs);
            if (OnRoomStateBroadcast != null) OnRoomStateBroadcast(room.RoomCode, snap);
            if (OnRoomExpired != null) OnRoomExpired(room.RoomCode, new SessionExpiredPayload
            {
                roomCode = room.RoomCode,
                title = "Dosya düştü",
                reason = "Soruşturma için tanınan yasal süre doldu. Dosya kilitlendi.",
                revealSolution = room.CaseDef.revealSolutionOnExpire
            });
        }

        private void ProcessDisconnectOnRoomLocked(RoomInstance room, string memberId, bool intentional, long serverNowUnixMs)
        {
            MemberSlot slot = FindMemberLocked(room, memberId);
            if (slot == null) return;

            if (intentional)
            {
                RemoveMemberCompletelyLocked(room, slot, serverNowUnixMs);
                if (room.Phase != RoomLifecyclePhase.Closed)
                {
                    if (OnRoomStateBroadcast != null) OnRoomStateBroadcast(room.RoomCode, BuildSnapshotLocked(room, serverNowUnixMs));
                }
                return;
            }

            slot.IsConnected = false;
            slot.DisconnectedAtUnixMs = serverNowUnixMs;

            EvidenceItemState ev;
            if (!string.IsNullOrEmpty(slot.HeldEvidenceId) &&
                room.EvidenceById.TryGetValue(slot.HeldEvidenceId, out ev) &&
                ev.HolderMemberId == memberId)
            {
                ev.HolderDisconnectedAtUnixMs = serverNowUnixMs;
            }

            if (room.ManagerMemberId == memberId)
            {
                TransferManagerToNextEligibleLocked(room);
            }

            if (OnRoomStateBroadcast != null) OnRoomStateBroadcast(room.RoomCode, BuildSnapshotLocked(room, serverNowUnixMs));
        }

        private void RemoveMemberCompletelyLocked(RoomInstance room, MemberSlot slot, long serverNowUnixMs)
        {
            EvidenceItemState ev;
            if (!string.IsNullOrEmpty(slot.HeldEvidenceId) &&
                room.EvidenceById.TryGetValue(slot.HeldEvidenceId, out ev) &&
                ev.HolderMemberId == slot.MemberId)
            {
                ClearEvidenceLockLocked(room, ev);
            }

            room.Members.Remove(slot);

            if (room.Members.Count == 0)
            {
                room.Phase = RoomLifecyclePhase.Closed;
                return;
            }

            if (room.ManagerMemberId == slot.MemberId)
            {
                TransferManagerToNextEligibleLocked(room);
            }
        }

        private static void TransferManagerToNextEligibleLocked(RoomInstance room)
        {
            for (int i = 0; i < room.Members.Count; i++)
            {
                if (room.Members[i].IsConnected)
                {
                    room.ManagerMemberId = room.Members[i].MemberId;
                    return;
                }
            }

            if (room.Members.Count > 0)
            {
                room.ManagerMemberId = room.Members[0].MemberId;
            }
        }

        private static void ClearEvidenceLockLocked(RoomInstance room, EvidenceItemState ev)
        {
            if (!string.IsNullOrEmpty(ev.HolderMemberId))
            {
                MemberSlot holder = FindMemberLocked(room, ev.HolderMemberId);
                if (holder != null && holder.HeldEvidenceId == ev.EvidenceId)
                {
                    holder.HeldEvidenceId = string.Empty;
                }
            }

            ev.HolderMemberId = string.Empty;
            ev.HolderNickname = string.Empty;
            ev.HoldId = string.Empty;
            ev.HolderDisconnectedAtUnixMs = 0;
        }

        private static void RegisterDefaultOfficeEvidenceLocked(RoomInstance room)
        {
            // Masadaki 3 fiziksel test belgesinin dünya koordinatları
            room.EvidenceById["test_doc_a"] = new EvidenceItemState { EvidenceId = "test_doc_a", HomeX = -0.34f, HomeY = 0.80f, HomeZ = 0.10f };
            room.EvidenceById["test_doc_b"] = new EvidenceItemState { EvidenceId = "test_doc_b", HomeX = 0.08f, HomeY = 0.80f, HomeZ = 0.33f };
            room.EvidenceById["test_doc_c"] = new EvidenceItemState { EvidenceId = "test_doc_c", HomeX = 0.46f, HomeY = 0.80f, HomeZ = 0.07f };
        }

        private static RoomStateSnapshotDto BuildSnapshotLocked(RoomInstance room, long serverNowUnixMs)
        {
            int remSec = 0;
            if (room.Phase == RoomLifecyclePhase.InProgress && room.ExpiresAtUnixMs > 0)
            {
                long remMs = Math.Max(0L, room.ExpiresAtUnixMs - serverNowUnixMs);
                remSec = (int)Math.Ceiling(remMs / 1000.0);
            }
            else if (room.Phase == RoomLifecyclePhase.Lobby)
            {
                remSec = room.CaseDef.durationSeconds;
            }

            var snap = new RoomStateSnapshotDto
            {
                roomCode = room.RoomCode,
                roomSessionId = room.RoomSessionId,
                isPublic = room.IsPublic,
                maxPlayers = room.MaxPlayers,
                phase = room.Phase,
                managerMemberId = room.ManagerMemberId,
                caseId = room.CaseDef.caseId,
                caseTitle = room.CaseDef.displayTitle,
                caseVersion = room.CaseDef.caseVersion,
                durationSeconds = room.CaseDef.durationSeconds,
                startAtUnixMs = room.StartAtUnixMs,
                expiresAtUnixMs = room.ExpiresAtUnixMs,
                remainingSeconds = remSec,
                revealSolutionOnExpire = room.CaseDef.revealSolutionOnExpire
            };

            for (int i = 0; i < room.Members.Count; i++)
            {
                MemberSlot m = room.Members[i];
                snap.members.Add(new RoomMemberStateDto
                {
                    memberId = m.MemberId,
                    nickname = m.Nickname,
                    characterId = m.CharacterId,
                    seatIndex = m.SeatIndex,
                    isReady = m.IsReady,
                    isManager = m.MemberId == room.ManagerMemberId,
                    isConnected = m.IsConnected,
                    posX = m.PosX,
                    posY = m.PosY,
                    posZ = m.PosZ,
                    yaw = m.Yaw,
                    animState = m.AnimState,
                    heldEvidenceId = m.HeldEvidenceId,
                    occupiedChairId = m.OccupiedChairId
                });
            }

            foreach (EvidenceItemState ev in room.EvidenceById.Values)
            {
                snap.evidenceLocks.Add(new EvidenceLockStateDto
                {
                    evidenceId = ev.EvidenceId,
                    holderMemberId = ev.HolderMemberId,
                    holderNickname = ev.HolderNickname,
                    holdId = ev.HoldId,
                    holdVersion = ev.HoldVersion,
                    homeX = ev.HomeX,
                    homeY = ev.HomeY,
                    homeZ = ev.HomeZ
                });
            }

            return snap;
        }

        private bool IsRateLimitedLocked(string clientKey, long nowMs)
        {
            RateLimitBucket b;
            return rateLimitsByClientKey.TryGetValue(clientKey, out b) && b.LockedUntilUnixMs > nowMs;
        }

        private void RecordFailedJoinAttemptLocked(string clientKey, long nowMs)
        {
            RateLimitBucket b;
            if (!rateLimitsByClientKey.TryGetValue(clientKey, out b))
            {
                b = new RateLimitBucket();
                rateLimitsByClientKey[clientKey] = b;
            }

            b.FailedCount++;
            if (b.FailedCount >= config.MaxFailedJoinAttempts)
            {
                b.LockedUntilUnixMs = nowMs + (long)(config.JoinLockoutSeconds * 1000.0);
                b.FailedCount = 0;
            }
        }

        private void ResetRateLimitLocked(string clientKey)
        {
            rateLimitsByClientKey.Remove(clientKey);
        }

        private string GenerateUniqueRoomCodeLocked()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            byte[] rnd = new byte[6];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create())
            {
                for (int attempt = 0; attempt < 50; attempt++)
                {
                    rng.GetBytes(rnd);
                    char[] buf = new char[6];
                    for (int i = 0; i < 6; i++) buf[i] = chars[rnd[i] % chars.Length];
                    string code = new string(buf);
                    if (!roomsByCode.ContainsKey(code)) return code;
                }
            }
            return "VK" + (roomsByCode.Count + 1000);
        }

        private static MemberSlot FindMemberLocked(RoomInstance room, string memberId)
        {
            for (int i = 0; i < room.Members.Count; i++)
            {
                if (room.Members[i].MemberId == memberId) return room.Members[i];
            }
            return null;
        }

        private static int AllocateLowestFreeSeatLocked(RoomInstance room)
        {
            for (int seat = 0; seat < room.MaxPlayers; seat++)
            {
                bool taken = false;
                for (int i = 0; i < room.Members.Count; i++)
                {
                    if (room.Members[i].SeatIndex == seat) { taken = true; break; }
                }
                if (!taken) return seat;
            }
            return room.Members.Count;
        }

        private static string PickAvailableCharacterLocked(RoomInstance room, string preferred)
        {
            if (!string.IsNullOrWhiteSpace(preferred) && IsValidCharacterId(preferred) && !IsCharacterTakenLocked(room, preferred))
            {
                return preferred;
            }

            for (int i = 0; i < AllValidCharacterIds.Length; i++)
            {
                if (!IsCharacterTakenLocked(room, AllValidCharacterIds[i]))
                {
                    return AllValidCharacterIds[i];
                }
            }
            return AllValidCharacterIds[0];
        }

        private static bool IsCharacterTakenLocked(RoomInstance room, string charId)
        {
            for (int i = 0; i < room.Members.Count; i++)
            {
                if (string.Equals(room.Members[i].CharacterId, charId, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        private static bool IsValidCharacterId(string charId)
        {
            for (int i = 0; i < AllValidCharacterIds.Length; i++)
            {
                if (AllValidCharacterIds[i] == charId) return true;
            }
            return false;
        }

        private static string FindStrokeAuthorLocked(EvidenceItemState ev, string strokeId)
        {
            for (int i = 0; i < ev.AnnotationLog.Count; i++)
            {
                NetAnnotationOpDto op = ev.AnnotationLog[i];
                if (op.opKind == 0 && op.targetStrokeId == strokeId) return op.authorId;
            }
            return string.Empty;
        }

        private static float Clamp(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private static RoomJoinResultPayload FailJoin(string msg)
        {
            return new RoomJoinResultPayload
            {
                success = false,
                genericErrorMessage = msg
            };
        }
    }
}
