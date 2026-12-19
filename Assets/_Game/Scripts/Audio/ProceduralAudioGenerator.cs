using UnityEngine;

namespace VakaOdasi.Audio
{
    public static class ProceduralAudioGenerator
    {
        public static AudioClip CreateNightOfficeAmbience(int sampleRate = 22050, float durationSeconds = 6f)
        {
            int totalSamples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * durationSeconds));
            float[] data = new float[totalSamples];

            System.Random rng = new System.Random(1984);
            float rainLp = 0f;
            float ventLp = 0f;
            float cityPhase = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Hafif yağmur (yumuşak bant geçiren)
                rainLp = rainLp * 0.88f + white * 0.12f;
                float rain = (white - rainLp) * 0.045f + rainLp * 0.03f;

                // Havalandırma düşük uğultusu
                ventLp = ventLp * 0.992f + white * 0.008f;
                float vent = ventLp * 0.16f;

                // Uzaktan şehir uğultusu (düşük frekanslı hafif dalgalanma)
                cityPhase += (2f * Mathf.PI * 58f) / sampleRate;
                float city = Mathf.Sin(cityPhase) * 0.012f;

                // Döngü başı ve sonunda pürüzsüz çapraz geçiş
                float t = (float)i / totalSamples;
                float fade = 1f;
                if (t < 0.04f) fade = t / 0.04f;
                else if (t > 0.96f) fade = (1f - t) / 0.04f;

                data[i] = Mathf.Clamp((rain + vent + city) * fade, -0.5f, 0.5f);
            }

            AudioClip clip = AudioClip.Create("Procedural_NightOfficeAmbience", totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreatePaperRustleClip(int sampleRate = 22050)
        {
            int totalSamples = Mathf.RoundToInt(sampleRate * 0.24f);
            float[] data = new float[totalSamples];
            System.Random rng = new System.Random(4021);
            float lp = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float env = Mathf.Sin(t * Mathf.PI) * Mathf.Exp(-t * 3.2f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + white * 0.28f;
                float crisp = (white - lp) * 0.35f;
                data[i] = Mathf.Clamp(crisp * env, -0.7f, 0.7f);
            }

            AudioClip clip = AudioClip.Create("Procedural_PaperRustle", totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateDrawerSlideClip(int sampleRate = 22050)
        {
            int totalSamples = Mathf.RoundToInt(sampleRate * 0.42f);
            float[] data = new float[totalSamples];
            System.Random rng = new System.Random(7731);
            float lp = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float env = Mathf.Sin(t * Mathf.PI);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.965f + white * 0.035f;
                float thud = t > 0.85f ? Mathf.Sin((t - 0.85f) * 90f) * 0.14f * (1f - (t - 0.85f) / 0.15f) : 0f;
                data[i] = Mathf.Clamp(lp * 0.42f * env + thud, -0.7f, 0.7f);
            }

            AudioClip clip = AudioClip.Create("Procedural_DrawerSlide", totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateTvSwitchClip(int sampleRate = 22050)
        {
            int totalSamples = Mathf.RoundToInt(sampleRate * 0.14f);
            float[] data = new float[totalSamples];
            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / totalSamples;
                float click = Mathf.Exp(-t * 28f) * Mathf.Sin(t * 2400f) * 0.38f;
                float hum = Mathf.Exp(-t * 10f) * Mathf.Sin(t * 320f) * 0.12f;
                data[i] = Mathf.Clamp(click + hum, -0.6f, 0.6f);
            }

            AudioClip clip = AudioClip.Create("Procedural_TvSwitch", totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
