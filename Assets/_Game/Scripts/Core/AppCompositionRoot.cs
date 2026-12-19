using System;
using UnityEngine;
using VakaOdasi.Data;
using VakaOdasi.Services;

namespace VakaOdasi.Core
{
    public sealed class AppCompositionRoot : MonoBehaviour
    {
        [SerializeField] private ProjectBrandConfig brandConfig;
        [SerializeField] private CharacterCatalog characterCatalog;

        public AppServices Services { get; private set; }
        public event Action<UserSettingsData> OnSettingsApplied;

        private bool isInitialized;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        public void InitializeIfNeeded()
        {
            if (isInitialized)
            {
                return;
            }

            if (brandConfig == null)
            {
                brandConfig = ScriptableObject.CreateInstance<ProjectBrandConfig>();
            }

            if (characterCatalog == null)
            {
                characterCatalog = ScriptableObject.CreateInstance<CharacterCatalog>();
                characterCatalog.PopulateDefaultRoster();
            }

            var settingsStore = new PlayerPrefsSettingsStore();
            var evidenceService = new LocalEvidenceService();
            Services = new AppServices(
                brandConfig,
                characterCatalog,
                new LocalOfflineRoomService(),
                evidenceService,
                new CollaborativeAnnotationService(evidenceService),
                new FreeExplorationClock(),
                new OfflineCommunicationService(),
                new LocalNoCatalogEntitlementService(),
                settingsStore);

            settingsStore.OnSettingsChanged += HandleSettingsChanged;
            settingsStore.Load();

            EnsureSingleAudioListener();
            isInitialized = true;
        }

        private void Update()
        {
            if (isInitialized && Services != null)
            {
                Services.SessionClock.Tick(Time.deltaTime);
            }
        }

        private void OnDestroy()
        {
            if (Services != null && Services.SettingsStore != null)
            {
                Services.SettingsStore.OnSettingsChanged -= HandleSettingsChanged;
            }
        }

        private void HandleSettingsChanged(UserSettingsData settings)
        {
            AudioListener.volume = settings.MasterVolume;

            int qualityIndex = Mathf.Clamp((int)settings.QualityTier, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            if (QualitySettings.names.Length > 0 && QualitySettings.GetQualityLevel() != qualityIndex)
            {
                QualitySettings.SetQualityLevel(qualityIndex, true);
            }

            OnSettingsApplied?.Invoke(settings);
        }

        public static void EnsureSingleAudioListener()
        {
#if UNITY_6000_5_OR_NEWER
            AudioListener[] listeners = FindObjectsByType<AudioListener>();
#else
            AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
#endif
            bool foundEnabled = false;
            for (int i = 0; i < listeners.Length; i++)
            {
                if (!listeners[i].enabled)
                {
                    continue;
                }

                if (!foundEnabled)
                {
                    foundEnabled = true;
                }
                else
                {
                    listeners[i].enabled = false;
                }
            }
        }
    }
}
