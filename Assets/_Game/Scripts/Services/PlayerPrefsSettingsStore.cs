using System;
using UnityEngine;
using VakaOdasi.Data;

namespace VakaOdasi.Services
{
    public sealed class PlayerPrefsSettingsStore : ISettingsStore
    {
        private readonly string storageKey;
        private UserSettingsData current = new UserSettingsData();

        public UserSettingsData Current => current;
        public event Action<UserSettingsData> OnSettingsChanged;

        public PlayerPrefsSettingsStore(string key = "VakaOdasi_LocalSettings_v1")
        {
            storageKey = string.IsNullOrWhiteSpace(key) ? "VakaOdasi_LocalSettings_v1" : key;
        }

        public void Load()
        {
            if (PlayerPrefs.HasKey(storageKey))
            {
                string json = PlayerPrefs.GetString(storageKey, string.Empty);
                if (!string.IsNullOrEmpty(json))
                {
                    try
                    {
                        UserSettingsData loaded = JsonUtility.FromJson<UserSettingsData>(json);
                        if (loaded != null)
                        {
                            current = loaded;
                            current.Clamp();
                            OnSettingsChanged?.Invoke(current);
                            return;
                        }
                    }
                    catch (Exception)
                    {
                        // Bozuk yerel kayıt durumunda güvenli varsayılanlara dön.
                    }
                }
            }

            current = new UserSettingsData();
            current.Clamp();
            OnSettingsChanged?.Invoke(current);
        }

        public void Save(UserSettingsData settings)
        {
            current = settings ?? new UserSettingsData();
            current.Clamp();
            string json = JsonUtility.ToJson(current);
            PlayerPrefs.SetString(storageKey, json);
            PlayerPrefs.Save();
            OnSettingsChanged?.Invoke(current);
        }

        public void ResetToDefaults()
        {
            Save(new UserSettingsData());
        }
    }
}
