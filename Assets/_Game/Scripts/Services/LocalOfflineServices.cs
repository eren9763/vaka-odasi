using System;
using System.Collections.Generic;
using VakaOdasi.Data;

namespace VakaOdasi.Services
{
    public sealed class LocalOfflineRoomService : IRoomService
    {
        private static readonly IReadOnlyList<PublicRoomSampleRow> EmptyList = Array.Empty<PublicRoomSampleRow>();

        public bool IsOnlineAvailable => false;
        public bool CanCreateLiveRoom => false;
        public string OfflineReason => "Çevrim içi oda servisi Aşama 1 yerel prototipte kapalıdır.";

        public IReadOnlyList<PublicRoomSampleRow> GetPublicRooms()
        {
            return EmptyList;
        }

        public JoinValidationResult ValidateJoinRequest(string roomCode, string password, bool isPrivateRoom)
        {
            return JoinCodeValidator.Validate(roomCode, password, isPrivateRoom);
        }
    }

    public sealed class LocalEvidenceService : IEvidenceService
    {
        private string heldDocumentId = string.Empty;

        public string HeldDocumentId => heldDocumentId;
        public bool IsHoldingDocument => !string.IsNullOrEmpty(heldDocumentId);
        public event Action<string> OnHeldDocumentChanged;

        public bool TryPickUp(string documentId)
        {
            if (string.IsNullOrWhiteSpace(documentId))
            {
                return false;
            }

            if (IsHoldingDocument && heldDocumentId != documentId)
            {
                return false;
            }

            heldDocumentId = documentId;
            OnHeldDocumentChanged?.Invoke(heldDocumentId);
            return true;
        }

        public bool TryRelease(string documentId)
        {
            if (!IsHoldingDocument || heldDocumentId != documentId)
            {
                return false;
            }

            heldDocumentId = string.Empty;
            OnHeldDocumentChanged?.Invoke(heldDocumentId);
            return true;
        }

        public void ForceReleaseAll()
        {
            if (!IsHoldingDocument)
            {
                return;
            }

            heldDocumentId = string.Empty;
            OnHeldDocumentChanged?.Invoke(heldDocumentId);
        }
    }

    public sealed class LocalStubAnnotationStore : IAnnotationStore
    {
        public bool IsEnabledInCurrentStage => false;
        public string DisabledReason => "Kalem ve işaretleme araçları Aşama 1 yerel prototipte devre dışıdır.";

        public void ClearAll()
        {
        }
    }

    public sealed class FreeExplorationClock : ISessionClock
    {
        public bool IsFreeExploration => true;
        public string DisplayLabel => "Serbest keşif";
        public float ElapsedSeconds { get; private set; }

        public void Tick(float deltaTime)
        {
            if (deltaTime > 0f)
            {
                ElapsedSeconds += deltaTime;
            }
        }

        public void Reset()
        {
            ElapsedSeconds = 0f;
        }
    }

    public sealed class OfflineCommunicationService : ICommunicationService
    {
        public bool IsOnline => false;
        public bool IsMicrophonePermissionRequested => false;
        public string StatusLabel => "Çevrim dışı";
        public string OfflineNotice => "Yerel keşif modunda sesli ve yazılı iletişim kapalıdır. Mikrofon izni istenmez.";
    }

    public sealed class LocalNoCatalogEntitlementService : IEntitlementService
    {
        private static readonly IReadOnlyList<string> EmptyCatalog = Array.Empty<string>();

        public bool HasPublishedCases => false;
        public string EmptyCatalogMessage => "Henüz yayımlanmış dava yok";

        public IReadOnlyList<string> GetAvailableCaseIds()
        {
            return EmptyCatalog;
        }
    }
}
