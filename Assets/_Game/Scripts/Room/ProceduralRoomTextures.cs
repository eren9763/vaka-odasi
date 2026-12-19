using UnityEngine;
using VakaOdasi.Data;

namespace VakaOdasi.Room
{
    public static class ProceduralRoomTextures
    {
        public static Texture2D CreateWoodGrainTexture(Color baseTone, Color darkGrain, int width = 256, int height = 256)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            Color[] px = new Color[width * height];

            for (int y = 0; y < height; y++)
            {
                float ny = (float)y / height;
                for (int x = 0; x < width; x++)
                {
                    float nx = (float)x / width;
                    float wave = Mathf.Sin((nx * 14f + Mathf.PerlinNoise(nx * 3.5f, ny * 1.8f) * 2.6f) * Mathf.PI);
                    float fine = Mathf.PerlinNoise(nx * 42f, ny * 6f) * 0.25f;
                    float t = Mathf.Clamp01((wave * 0.5f + 0.5f) * 0.72f + fine);
                    px[y * width + x] = Color.Lerp(darkGrain, baseTone, t);
                }
            }

            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D CreateParquetFloorTexture(int width = 512, int height = 512)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            Color plankA = ColorPalette.Hex("#3E2D22");
            Color plankB = ColorPalette.Hex("#33241B");
            Color groove = ColorPalette.Hex("#1A130E");
            Color[] px = new Color[width * height];

            int plankH = height / 8;
            int plankW = width / 2;

            for (int y = 0; y < height; y++)
            {
                int rowIdx = y / plankH;
                int offset = (rowIdx % 2) * (plankW / 2);
                bool isHBorder = (y % plankH) < 2;

                for (int x = 0; x < width; x++)
                {
                    int shiftedX = (x + offset) % width;
                    bool isVBorder = (shiftedX % plankW) < 2;

                    if (isHBorder || isVBorder)
                    {
                        px[y * width + x] = groove;
                        continue;
                    }

                    int plankSeed = rowIdx * 7 + (shiftedX / plankW) * 13;
                    float plankVar = ((plankSeed % 5) - 2) * 0.03f;
                    float nx = (float)x / width;
                    float ny = (float)y / height;
                    float grain = Mathf.PerlinNoise(nx * 8f + plankSeed, ny * 46f) * 0.65f +
                                  Mathf.Sin((ny * 28f + Mathf.PerlinNoise(nx * 4f, ny * 4f) * 2f) * Mathf.PI) * 0.18f;

                    Color c = Color.Lerp(plankB, plankA, Mathf.Clamp01(grain + plankVar));
                    px[y * width + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D CreatePlasterWallTexture(Color baseColor, int size = 256)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n1 = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) - 0.5f;
                    float n2 = Mathf.PerlinNoise(x * 0.35f + 19f, y * 0.35f + 7f) - 0.5f;
                    float delta = n1 * 0.055f + n2 * 0.025f;
                    px[y * size + x] = new Color(
                        Mathf.Clamp01(baseColor.r + delta),
                        Mathf.Clamp01(baseColor.g + delta),
                        Mathf.Clamp01(baseColor.b + delta),
                        1f);
                }
            }

            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D CreateCorkTexture(int size = 256)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            Color lightCork = ColorPalette.Hex("#9C7452");
            Color darkCork = ColorPalette.Hex("#6B4B32");
            Color[] px = new Color[size * size];
            System.Random rng = new System.Random(5123);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.24f, y * 0.24f) * 0.6f + ((float)rng.NextDouble() * 0.4f);
                    px[y * size + x] = Color.Lerp(darkCork, lightCork, Mathf.Clamp01(n));
                }
            }

            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D CreateLeatherTexture(Color baseColor, int size = 256)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            Color[] px = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float pebble = Mathf.PerlinNoise(x * 0.42f, y * 0.42f) - 0.5f;
                    float crease = Mathf.PerlinNoise(x * 0.06f + 11f, y * 0.14f) - 0.5f;
                    float d = pebble * 0.07f + crease * 0.05f;
                    px[y * size + x] = new Color(
                        Mathf.Clamp01(baseColor.r + d),
                        Mathf.Clamp01(baseColor.g + d),
                        Mathf.Clamp01(baseColor.b + d),
                        1f);
                }
            }

            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D CreateTestDocumentTexture(string labelCode, string docCode, int width = 768, int height = 1024)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.name = $"Tex_TestDocument_{labelCode}";
            Color paper = ColorPalette.OffWhite;
            Color ink = new Color(0.14f, 0.16f, 0.17f, 1f);
            Color rule = new Color(0.14f, 0.16f, 0.17f, 0.24f);
            Color margin = new Color(0.588f, 0.247f, 0.224f, 0.35f);
            Color accent = ColorPalette.PalePetrol;

            Color[] pixels = new Color[width * height];
            System.Random rng = new System.Random(labelCode.GetHashCode());

            for (int i = 0; i < pixels.Length; i++)
            {
                float grain = ((float)rng.NextDouble() - 0.5f) * 0.028f;
                pixels[i] = new Color(
                    Mathf.Clamp01(paper.r + grain),
                    Mathf.Clamp01(paper.g + grain * 0.9f),
                    Mathf.Clamp01(paper.b + grain * 0.8f),
                    1f);
            }

            void DrawRect(int x0, int y0, int w, int h, Color c)
            {
                int x1 = Mathf.Clamp(x0 + w, 0, width);
                int y1 = Mathf.Clamp(y0 + h, 0, height);
                x0 = Mathf.Clamp(x0, 0, width);
                y0 = Mathf.Clamp(y0, 0, height);
                for (int y = y0; y < y1; y++)
                {
                    int row = y * width;
                    for (int x = x0; x < x1; x++)
                    {
                        pixels[row + x] = Color.Lerp(pixels[row + x], c, c.a);
                    }
                }
            }

            int pad = 42;
            DrawRect(pad, pad, width - pad * 2, 3, ink);
            DrawRect(pad, height - pad - 3, width - pad * 2, 3, ink);
            DrawRect(pad, pad, 3, height - pad * 2, ink);
            DrawRect(width - pad - 3, pad, 3, height - pad * 2, ink);

            int[] cx = { 22, width - 22 };
            int[] cy = { 22, height - 22 };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iy = 0; iy < 2; iy++)
                {
                    DrawRect(cx[ix] - 10, cy[iy] - 1, 20, 2, ink);
                    DrawRect(cx[ix] - 1, cy[iy] - 10, 2, 20, ink);
                }
            }

            DrawRect(pad + 18, height - 135, width - (pad + 18) * 2, 54, new Color(accent.r, accent.g, accent.b, 0.16f));
            DrawRect(pad + 18, height - 138, width - (pad + 18) * 2, 3, accent);
            DrawRect(pad + 78, pad + 24, 2, height - 190, margin);

            for (int y = pad + 80; y < height - 180; y += 34)
            {
                DrawRect(pad + 24, y, width - (pad + 24) * 2, 2, rule);
            }

            int seedOffset = labelCode == "A" ? 0 : (labelCode == "B" ? 1 : 2);
            DrawRect(pad + 96, height - 240, 280 + seedOffset * 40, 12, new Color(ink.r, ink.g, ink.b, 0.72f));
            DrawRect(pad + 96, height - 274, 420 - seedOffset * 30, 8, new Color(ink.r, ink.g, ink.b, 0.38f));
            DrawRect(pad + 96, height - 308, 390, 8, new Color(ink.r, ink.g, ink.b, 0.38f));
            DrawRect(pad + 96, height - 410, 440, 8, new Color(ink.r, ink.g, ink.b, 0.32f));
            DrawRect(pad + 96, height - 444, 360, 8, new Color(ink.r, ink.g, ink.b, 0.32f));

            for (int i = 0; i < 6; i++)
            {
                float v = 0.15f + i * 0.14f;
                DrawRect(pad + 96 + i * 74, pad + 32, 62, 26, new Color(v, v, v, 1f));
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D CreateTvCalibrationTexture(int width = 512, int height = 288, float phase = 0f)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.name = "Tex_TvCalibration";
            UpdateTvCalibrationTexture(tex, phase);
            return tex;
        }

        public static void UpdateTvCalibrationTexture(Texture2D tex, float phase)
        {
            if (tex == null) return;
            int width = tex.width;
            int height = tex.height;
            Color32[] pixels = new Color32[width * height];

            Color32[] bars =
            {
                (Color32)ColorPalette.OffWhite,
                (Color32)ColorPalette.Brass,
                (Color32)ColorPalette.PalePetrol,
                new Color32(58, 72, 74, 255),
                (Color32)ColorPalette.WarningBurgundy,
                new Color32(42, 48, 52, 255),
                (Color32)ColorPalette.Charcoal
            };

            int scanlineY = Mathf.FloorToInt(Mathf.Repeat(phase * 0.35f, 1f) * height);
            float centerX = width * 0.5f;
            float centerY = height * 0.5f;
            float radius = height * 0.30f;

            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                bool isBottomStrip = y < height / 5;
                bool isScanline = Mathf.Abs(y - scanlineY) <= 1;

                for (int x = 0; x < width; x++)
                {
                    Color32 c;
                    if (isBottomStrip)
                    {
                        byte gray = (byte)(30 + (x * 190 / width));
                        c = new Color32(gray, gray, gray, 255);
                    }
                    else
                    {
                        int barIndex = Mathf.Clamp(x * bars.Length / width, 0, bars.Length - 1);
                        c = bars[barIndex];
                    }

                    float dx = x - centerX;
                    float dy = y - centerY;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (Mathf.Abs(dist - radius) < 2.2f || (Mathf.Abs(dx) < 1.2f && Mathf.Abs(dy) < radius) || (Mathf.Abs(dy) < 1.2f && Mathf.Abs(dx) < radius))
                    {
                        c = (Color32)ColorPalette.OffWhite;
                    }

                    if (isScanline)
                    {
                        c = new Color32(
                            (byte)Mathf.Min(255, c.r + 36),
                            (byte)Mathf.Min(255, c.g + 36),
                            (byte)Mathf.Min(255, c.b + 36),
                            255);
                    }

                    pixels[row + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
        }
    }
}
