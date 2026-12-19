using VakaOdasi.Data;
using VakaOdasi.Services;

namespace VakaOdasi.Core
{
    public sealed class AppServices
    {
        public ProjectBrandConfig BrandConfig { get; }
        public CharacterCatalog CharacterCatalog { get; }
        public IRoomService RoomService { get; }
        public IEvidenceService EvidenceService { get; }
        public IAnnotationStore AnnotationStore { get; }
        public ISessionClock SessionClock { get; }
        public ICommunicationService CommunicationService { get; }
        public IEntitlementService EntitlementService { get; }
        public ISettingsStore SettingsStore { get; }

        public AppServices(
            ProjectBrandConfig brandConfig,
            CharacterCatalog characterCatalog,
            IRoomService roomService,
            IEvidenceService evidenceService,
            IAnnotationStore annotationStore,
            ISessionClock sessionClock,
            ICommunicationService communicationService,
            IEntitlementService entitlementService,
            ISettingsStore settingsStore)
        {
            BrandConfig = brandConfig;
            CharacterCatalog = characterCatalog;
            RoomService = roomService;
            EvidenceService = evidenceService;
            AnnotationStore = annotationStore;
            SessionClock = sessionClock;
            CommunicationService = communicationService;
            EntitlementService = entitlementService;
            SettingsStore = settingsStore;
        }
    }
}
