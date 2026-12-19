using System;
using System.Collections.Generic;
using VakaOdasi.Data;

namespace VakaOdasi.Services
{
    public interface IRoomService
    {
        bool IsOnlineAvailable { get; }
        bool CanCreateLiveRoom { get; }
        string OfflineReason { get; }
        IReadOnlyList<PublicRoomSampleRow> GetPublicRooms();
        JoinValidationResult ValidateJoinRequest(string roomCode, string password, bool isPrivateRoom);
    }

    public interface IEvidenceService
    {
        string HeldDocumentId { get; }
        int CurrentOwnershipEpoch { get; }
        bool IsHoldingDocument { get; }
        event Action<string> OnHeldDocumentChanged;
        int GetOwnershipEpoch(string documentId);
        int AdvanceOwnershipEpoch(string documentId);
        bool TryPickUp(string documentId);
        bool TryRelease(string documentId);
        void ForceReleaseAll();
    }

    public interface IAnnotationStore
    {
        bool IsEnabledInCurrentStage { get; }
        string DisabledReason { get; }
        string CurrentSessionId { get; }
        string CurrentCaseVersion { get; }
        string LocalAuthorId { get; }
        bool HideOtherAuthorsNotes { get; set; }
        bool IsAuthorityConnected { get; set; }

        event Action<string, string> OnPageAnnotationsChanged;
        event Action<string> OnStaleOwnershipRejected;

        void StartNewSession(string sessionId, string localAuthorId = null);
        AnnotationStrokeRecord AddStroke(
            string evidenceId,
            string pageId,
            AnnotationToolKind tool,
            string colorHex,
            float normalizedWidth,
            IReadOnlyList<NormalizedPoint> normalizedPoints,
            string noteText,
            int ownershipEpoch,
            string customAuthorId = null,
            string customAuthorName = null);

        bool TryDeleteStroke(string evidenceId, string pageId, string strokeId, string requestingAuthorId, int ownershipEpoch);
        bool TryEraseNearestOwnedAt(string evidenceId, string pageId, NormalizedPoint point, float radiusNormalized, string requestingAuthorId, int ownershipEpoch);
        bool CanUndo(string evidenceId, string pageId, string requestingAuthorId);
        bool CanRedo(string evidenceId, string pageId, string requestingAuthorId);
        bool TryUndo(string evidenceId, string pageId, string requestingAuthorId, int ownershipEpoch);
        bool TryRedo(string evidenceId, string pageId, string requestingAuthorId, int ownershipEpoch);

        IReadOnlyList<AnnotationStrokeRecord> GetVisibleStrokes(string evidenceId, string pageId);
        IReadOnlyList<AnnotationOperationRecord> GetOperationLog(string evidenceId, string pageId);
        int GetPendingAckCount(string evidenceId, string pageId);
        int GetRejectedStaleCount(string evidenceId, string pageId);

        void SavePageSnapshot(string evidenceId, string pageId, byte[] pngBytes);
        PageSnapshotRecord GetLatestSnapshot(string evidenceId, string pageId);
        void FlushBeforeRelease(string evidenceId, string pageId, byte[] finalSnapshotPng = null);
        void ImportServerOperationHistory(string sessionId, string evidenceId, IReadOnlyList<Networking.NetAnnotationOpDto> serverOps);
        event Action<string, AnnotationOperationRecord> OnLocalOperationRecorded;
        void ClearAll();
    }

    public interface ISessionClock
    {
        bool IsFreeExploration { get; }
        string DisplayLabel { get; }
        float ElapsedSeconds { get; }
        void Tick(float deltaTime);
        void Reset();
    }

    public interface ICommunicationService
    {
        bool IsOnline { get; }
        bool IsMicrophonePermissionRequested { get; }
        string StatusLabel { get; }
        string OfflineNotice { get; }
    }

    public interface IEntitlementService
    {
        bool HasPublishedCases { get; }
        string EmptyCatalogMessage { get; }
        IReadOnlyList<string> GetAvailableCaseIds();
    }

    public interface ISettingsStore
    {
        UserSettingsData Current { get; }
        event Action<UserSettingsData> OnSettingsChanged;
        void Load();
        void Save(UserSettingsData settings);
        void ResetToDefaults();
    }

    public readonly struct JoinValidationResult
    {
        public readonly bool IsValid;
        public readonly JoinCodePreviewState ErrorState;
        public readonly string Message;

        public JoinValidationResult(bool isValid, JoinCodePreviewState errorState, string message)
        {
            IsValid = isValid;
            ErrorState = errorState;
            Message = message;
        }
    }
}
