using System;
using System.Collections.Generic;

namespace VakaOdasi.Networking
{
    public enum RoomLifecyclePhase
    {
        Lobby = 0,
        InProgress = 1,
        Expired = 2,
        Closed = 3
    }

    [Serializable]
    public sealed class ServerSessionConfig
    {
        public int MaxPlayersPerRoom = 6;
        public double DocumentDropGraceSeconds = 15.0;
        public double SeatReconnectGraceSeconds = 120.0;
        public int MaxFailedJoinAttempts = 5;
        public double JoinLockoutSeconds = 30.0;
        public float MaxEvidenceInteractDistance = 3.25f;
        public int DefaultCaseDurationSeconds = 7200; // Tipik 7200 (2 saat) veya 10800 (3 saat)
    }

    [Serializable]
    public sealed class CaseSessionDefinition
    {
        public string caseId = "stage3_protocol_check";
        public string displayTitle = "Soruşturma Oturumu (Protokol Doğrulama)";
        public string caseVersion = "stage3-v1";
        public string language = "TR";
        public int durationSeconds = 7200; // 0 = Serbest keşif (süresiz)
        public bool revealSolutionOnExpire = false;
    }

    [Serializable]
    public sealed class NetNormalizedPointDto
    {
        public float x;
        public float y;
    }

    [Serializable]
    public sealed class NetAnnotationOpDto
    {
        public string operationId;
        public int opKind; // 0 = AddStroke, 1 = DeleteStroke
        public string sessionId;
        public string caseVersion;
        public string evidenceId;
        public string pageId;
        public string targetStrokeId;
        public string authorId;
        public string authorName;
        public int tool;
        public string colorHex;
        public float width;
        public string noteText;
        public List<NetNormalizedPointDto> points = new List<NetNormalizedPointDto>();
        public long revision;
    }

    [Serializable]
    public sealed class PublicRoomListingDto
    {
        public string roomCode;
        public string caseTitle;
        public string language;
        public int currentPlayers;
        public int maxPlayers;
        public string statusLabel;
        public bool isJoinable;
    }

    [Serializable]
    public sealed class RoomMemberStateDto
    {
        public string memberId;
        public string nickname;
        public string characterId;
        public int seatIndex;
        public bool isReady;
        public bool isManager;
        public bool isConnected;
        public float posX;
        public float posY;
        public float posZ;
        public float yaw;
        public int animState;
        public string heldEvidenceId;
        public string occupiedChairId;
    }

    [Serializable]
    public sealed class EvidenceLockStateDto
    {
        public string evidenceId;
        public string holderMemberId;
        public string holderNickname;
        public string holdId;
        public long holdVersion;
        public float homeX;
        public float homeY;
        public float homeZ;
    }

    [Serializable]
    public sealed class RoomStateSnapshotDto
    {
        public string roomCode;
        public string roomSessionId;
        public bool isPublic;
        public int maxPlayers;
        public RoomLifecyclePhase phase;
        public string managerMemberId;
        public string caseId;
        public string caseTitle;
        public string caseVersion;
        public int durationSeconds;
        public long startAtUnixMs;
        public long expiresAtUnixMs;
        public int remainingSeconds;
        public bool revealSolutionOnExpire;
        public List<RoomMemberStateDto> members = new List<RoomMemberStateDto>();
        public List<EvidenceLockStateDto> evidenceLocks = new List<EvidenceLockStateDto>();
    }

    [Serializable]
    public sealed class AuthHelloPayload
    {
        public string clientDeviceId;
        public string nickname;
        public string existingAuthToken;
    }

    [Serializable]
    public sealed class AuthWelcomePayload
    {
        public bool success;
        public string memberId;
        public string authToken;
        public long serverUnixMs;
        public string message;
    }

    [Serializable]
    public sealed class CreateRoomPayload
    {
        public bool isPublic;
        public string plainPassword; // Yalnızca taşıma sırasında kullanılır; loglanmaz ve saklanmaz
        public int maxPlayers;
        public string caseId;
        public int durationSeconds;
        public string preferredCharacterId;
    }

    [Serializable]
    public sealed class JoinRoomPayload
    {
        public string roomCode;
        public string plainPassword;
        public string reconnectSecret;
        public string preferredCharacterId;
    }

    [Serializable]
    public sealed class RoomJoinResultPayload
    {
        public bool success;
        public string roomCode;
        public string roomSessionId;
        public string reconnectSecret;
        public string assignedCharacterId;
        public int assignedSeatIndex;
        public string genericErrorMessage;
        public RoomStateSnapshotDto snapshot;
    }

    [Serializable]
    public sealed class SelectCharacterPayload
    {
        public string roomCode;
        public string desiredCharacterId;
    }

    [Serializable]
    public sealed class SelectCharacterResultPayload
    {
        public bool success;
        public string committedCharacterId;
        public string message;
        public RoomStateSnapshotDto snapshot;
    }

    [Serializable]
    public sealed class StartSessionResultPayload
    {
        public bool success;
        public string message;
        public RoomStateSnapshotDto snapshot;
    }

    [Serializable]
    public sealed class PlayerPosePayload
    {
        public string roomCode;
        public float posX;
        public float posY;
        public float posZ;
        public float yaw;
        public int animState;
        public string occupiedChairId;
    }

    [Serializable]
    public sealed class AcquireEvidencePayload
    {
        public string roomCode;
        public string evidenceId;
        public float playerX;
        public float playerY;
        public float playerZ;
        public bool hasClearLineOfSight;
    }

    [Serializable]
    public sealed class AcquireEvidenceResultPayload
    {
        public bool success;
        public string evidenceId;
        public string holdId;
        public long holdVersion;
        public string currentHolderNickname;
        public string message;
        public List<NetAnnotationOpDto> annotationHistory = new List<NetAnnotationOpDto>();
    }

    [Serializable]
    public sealed class ReleaseEvidencePayload
    {
        public string roomCode;
        public string evidenceId;
        public string holdId;
    }

    [Serializable]
    public sealed class ReleaseEvidenceResultPayload
    {
        public bool released;
        public bool ignoredStaleHoldId;
        public string message;
    }

    [Serializable]
    public sealed class SubmitAnnotationOpPayload
    {
        public string roomCode;
        public string evidenceId;
        public string holdId;
        public NetAnnotationOpDto operation;
    }

    [Serializable]
    public sealed class SubmitAnnotationResultPayload
    {
        public bool accepted;
        public string operationId;
        public long assignedRevision;
        public string reason;
    }

    [Serializable]
    public sealed class SessionTimeWarningPayload
    {
        public string roomCode;
        public int minutesRemaining;
        public string silentNotice;
    }

    [Serializable]
    public sealed class SessionExpiredPayload
    {
        public string roomCode;
        public string title;
        public string reason;
        public bool revealSolution;
    }

    /// <summary>
    /// 1) Kimlik Doğrulama Sorumluluk Sınırı
    /// </summary>
    public interface ISessionAuthAuthority
    {
        AuthWelcomePayload Authenticate(AuthHelloPayload request, long serverNowUnixMs);
        bool TryValidateToken(string authToken, out string memberId, out string nickname);
        void UpdateNickname(string authToken, string newNickname);
    }

    /// <summary>
    /// 2) Oda Keşfi Sorumluluk Sınırı (Özel odaları ve şifreleri asla dışarı vermez)
    /// </summary>
    public interface IRoomDirectoryAuthority
    {
        List<PublicRoomListingDto> QueryPublicRooms(bool joinableOnly);
    }

    /// <summary>
    /// 3) Bağlantı Taşıma Sorumluluk Sınırı (WebSocket / TCP / Unity Transport adaptörü)
    /// </summary>
    public interface INetworkClientTransport
    {
        bool IsConnected { get; }
        event Action OnConnected;
        event Action<string> OnDisconnected;
        event Action<string> OnRawMessageReceived;
        void Connect(string endpointUrl);
        void SendRaw(string wireMessage);
        void Disconnect();
        void Poll();
    }
}
