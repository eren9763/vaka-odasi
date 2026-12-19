using UnityEngine;
using VakaOdasi.Core;
using VakaOdasi.Data;

namespace VakaOdasi.Audio
{
    public sealed class RoomAudioController : MonoBehaviour
    {
        [SerializeField] private AppCompositionRoot compositionRoot;
        [SerializeField] private AudioSource ambienceSource;
        [SerializeField] private AudioSource sfxSource;

        private AudioClip paperClip;
        private AudioClip drawerClip;
        private AudioClip tvSwitchClip;
        private AudioClip ambienceClip;

        private void Awake()
        {
            if (ambienceSource == null)
            {
                ambienceSource = gameObject.AddComponent<AudioSource>();
                ambienceSource.loop = true;
                ambienceSource.playOnAwake = false;
                ambienceSource.spatialBlend = 0f;
            }

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.loop = false;
                sfxSource.playOnAwake = false;
                sfxSource.spatialBlend = 0f;
            }

            ambienceClip = ProceduralAudioGenerator.CreateNightOfficeAmbience();
            paperClip = ProceduralAudioGenerator.CreatePaperRustleClip();
            drawerClip = ProceduralAudioGenerator.CreateDrawerSlideClip();
            tvSwitchClip = ProceduralAudioGenerator.CreateTvSwitchClip();

            ambienceSource.clip = ambienceClip;
            ambienceSource.Play();
        }

        private void Start()
        {
            if (compositionRoot == null)
            {
                compositionRoot = FindFirstObjectByType<AppCompositionRoot>();
            }

            if (compositionRoot != null)
            {
                compositionRoot.InitializeIfNeeded();
                compositionRoot.OnSettingsApplied += ApplySettings;
                ApplySettings(compositionRoot.Services.SettingsStore.Current);
            }
        }

        private void OnDestroy()
        {
            if (compositionRoot != null)
            {
                compositionRoot.OnSettingsApplied -= ApplySettings;
            }
        }

        private void ApplySettings(UserSettingsData settings)
        {
            if (settings == null)
            {
                return;
            }

            if (ambienceSource != null)
            {
                ambienceSource.volume = settings.AmbientVolume * 0.65f;
            }

            if (sfxSource != null)
            {
                sfxSource.volume = Mathf.Clamp01(settings.MasterVolume);
            }
        }

        public void PlayPaperSound()
        {
            if (sfxSource != null && paperClip != null)
            {
                sfxSource.PlayOneShot(paperClip, 0.85f);
            }
        }

        public void PlayDrawerSound()
        {
            if (sfxSource != null && drawerClip != null)
            {
                sfxSource.PlayOneShot(drawerClip, 0.9f);
            }
        }

        public void PlayTvSwitchSound()
        {
            if (sfxSource != null && tvSwitchClip != null)
            {
                sfxSource.PlayOneShot(tvSwitchClip, 0.8f);
            }
        }
    }
}
