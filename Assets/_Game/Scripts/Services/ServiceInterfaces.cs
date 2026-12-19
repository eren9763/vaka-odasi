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
        bool IsHoldingDocument { get; }
        event Action<string> OnHeldDocumentChanged;
        bool TryPickUp(string documentId);
        bool TryRelease(string documentId);
        void ForceReleaseAll();
    }

    public interface IAnnotationStore
    {
        bool IsEnabledInCurrentStage { get; }
        string DisabledReason { get; }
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
