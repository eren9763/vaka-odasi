using System;

namespace VakaOdasi.Data
{
    public enum GraphicsQualityTier
    {
        Low = 0,
        Medium = 1,
        High = 2
    }

    [Serializable]
    public sealed class UserSettingsData
    {
        public string Nickname = "Dedektif";
        public string SelectedCharacterId = "det_f01";
        public bool ReduceMotion = false;
        public bool DisableCameraBob = false;
        public float LookSensitivity = 1.0f;
        public float MasterVolume = 0.85f;
        public float AmbientVolume = 0.70f;
        public float TextScale = 1.0f;
        public GraphicsQualityTier QualityTier = GraphicsQualityTier.Medium;

        public void Clamp()
        {
            Nickname = string.IsNullOrWhiteSpace(Nickname) ? "Dedektif" : Nickname.Trim();
            if (Nickname.Length > 20)
            {
                Nickname = Nickname.Substring(0, 20);
            }

            if (string.IsNullOrWhiteSpace(SelectedCharacterId))
            {
                SelectedCharacterId = "det_f01";
            }

            LookSensitivity = UnityEngine.Mathf.Clamp(LookSensitivity, 0.35f, 2.5f);
            MasterVolume = UnityEngine.Mathf.Clamp01(MasterVolume);
            AmbientVolume = UnityEngine.Mathf.Clamp01(AmbientVolume);
            TextScale = UnityEngine.Mathf.Clamp(TextScale, 0.85f, 1.35f);
        }
    }
}
