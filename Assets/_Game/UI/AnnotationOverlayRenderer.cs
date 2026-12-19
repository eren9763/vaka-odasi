using System.Collections.Generic;
using UnityEngine;
using VakaOdasi.Data;

namespace VakaOdasi.UI
{
    /// <summary>
    /// Orijinal belge dokusuna dokunmadan, 0-1 normalize içerik koordinatlarındaki çizimleri
    /// ayrı bir şeffaf RGBA32 katman dokusuna (overlay) çizer.
    /// </summary>
    public static class AnnotationOverlayRenderer
    {
        public static void ClearTexture(Texture2D overlay, Color32[] clearBuffer)
        {
            if (overlay == null || clearBuffer == null) return;
            overlay.SetPixels32(clearBuffer);
        }

        public static void RenderStrokes(
            Texture2D overlay,
            Color32[] pixelBuffer,
            IReadOnlyList<AnnotationStrokeRecord> strokes,
            IReadOnlyList<NormalizedPoint> draftPoints,
            AnnotationToolKind draftTool,
            Color draftColor,
            float draftWidthNormalized)
        {
            if (overlay == null || pixelBuffer == null) return;

            int w = overlay.width;
            int h = overlay.height;
            System.Array.Clear(pixelBuffer, 0, pixelBuffer.Length);

            if (strokes != null)
            {
                for (int i = 0; i < strokes.Count; i++)
                {
                    AnnotationStrokeRecord s = strokes[i];
                    if (s == null || s.tool == AnnotationToolKind.TextNote || s.points == null || s.points.Count == 0)
                    {
                        continue;
                    }

                    Color col = ColorPalette.Hex(s.colorHex);
                    bool isPending = s.syncState == AnnotationSyncState.PendingAck;
                    DrawStrokeToBuffer(pixelBuffer, w, h, s.points, s.tool, col, s.width, isPending);
                }
            }

            if (draftPoints != null && draftPoints.Count > 0 &&
                (draftTool == AnnotationToolKind.Pen || draftTool == AnnotationToolKind.Highlighter || draftTool == AnnotationToolKind.Strikeout))
            {
                DrawStrokeToBuffer(pixelBuffer, w, h, draftPoints, draftTool, draftColor, draftWidthNormalized, false);
            }

            overlay.SetPixels32(pixelBuffer);
            overlay.Apply(false, false);
        }

        private static void DrawStrokeToBuffer(
            Color32[] buffer,
            int texW,
            int texH,
            IReadOnlyList<NormalizedPoint> points,
            AnnotationToolKind tool,
            Color baseColor,
            float widthNorm,
            bool dashedPendingIndicator)
        {
            float alpha = tool == AnnotationToolKind.Highlighter ? 0.36f : 0.94f;
            if (dashedPendingIndicator && tool != AnnotationToolKind.Highlighter)
            {
                alpha *= 0.78f;
            }

            Color drawCol = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            int radiusPx = Mathf.Max(1, Mathf.RoundToInt(widthNorm * texW * 0.5f));
            if (tool == AnnotationToolKind.Highlighter)
            {
                radiusPx = Mathf.Max(4, Mathf.RoundToInt(widthNorm * texW * 0.9f));
            }

            if (tool == AnnotationToolKind.Strikeout && points.Count >= 2)
            {
                Vector2 p0 = ToPixel(points[0], texW, texH);
                Vector2 p1 = ToPixel(points[points.Count - 1], texW, texH);
                DrawSegment(buffer, texW, texH, p0, p1, radiusPx, drawCol, false, dashedPendingIndicator);
                return;
            }

            if (points.Count == 1)
            {
                Vector2 p0 = ToPixel(points[0], texW, texH);
                StampDisc(buffer, texW, texH, Mathf.RoundToInt(p0.x), Mathf.RoundToInt(p0.y), radiusPx, drawCol, tool == AnnotationToolKind.Highlighter);
                return;
            }

            for (int i = 1; i < points.Count; i++)
            {
                Vector2 a = ToPixel(points[i - 1], texW, texH);
                Vector2 b = ToPixel(points[i], texW, texH);
                DrawSegment(buffer, texW, texH, a, b, radiusPx, drawCol, tool == AnnotationToolKind.Highlighter, dashedPendingIndicator);
            }
        }

        private static Vector2 ToPixel(NormalizedPoint pt, int w, int h)
        {
            return new Vector2(Mathf.Clamp01(pt.x) * (w - 1), Mathf.Clamp01(pt.y) * (h - 1));
        }

        private static void DrawSegment(
            Color32[] buffer,
            int texW,
            int texH,
            Vector2 a,
            Vector2 b,
            int radius,
            Color col,
            bool isHighlighter,
            bool dashed)
        {
            float dist = Vector2.Distance(a, b);
            float stepSize = Mathf.Max(1f, radius * 0.42f);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist / stepSize));

            for (int s = 0; s <= steps; s++)
            {
                if (dashed && (s % 5 == 3 || s % 5 == 4))
                {
                    continue;
                }

                float t = (float)s / steps;
                int px = Mathf.RoundToInt(Mathf.Lerp(a.x, b.x, t));
                int py = Mathf.RoundToInt(Mathf.Lerp(a.y, b.y, t));
                StampDisc(buffer, texW, texH, px, py, radius, col, isHighlighter);
            }
        }

        private static void StampDisc(Color32[] buffer, int texW, int texH, int cx, int cy, int r, Color col, bool isHighlighter)
        {
            int xMin = Mathf.Max(0, cx - r);
            int xMax = Mathf.Min(texW - 1, cx + r);
            int yMin = Mathf.Max(0, cy - r);
            int yMax = Mathf.Min(texH - 1, cy + r);
            int rSq = r * r;

            Color32 src32 = (Color32)col;

            for (int y = yMin; y <= yMax; y++)
            {
                int dy = y - cy;
                int row = y * texW;
                for (int x = xMin; x <= xMax; x++)
                {
                    int dx = x - cx;
                    if (!isHighlighter && (dx * dx + dy * dy) > rSq)
                    {
                        continue;
                    }

                    int idx = row + x;
                    Color32 dst = buffer[idx];

                    if (dst.a == 0)
                    {
                        buffer[idx] = src32;
                    }
                    else if (isHighlighter)
                    {
                        // İşaretleyici kendi üstüne bindiğinde yazıyı kapatacak kadar koyulaşmaz
                        byte maxA = dst.a > src32.a ? dst.a : src32.a;
                        buffer[idx] = new Color32(
                            (byte)((dst.r + src32.r) / 2),
                            (byte)((dst.g + src32.g) / 2),
                            (byte)((dst.b + src32.b) / 2),
                            maxA);
                    }
                    else
                    {
                        float sa = col.a;
                        float inv = 1f - sa;
                        buffer[idx] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(col.r * 255f * sa + dst.r * inv), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(col.g * 255f * sa + dst.g * inv), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(col.b * 255f * sa + dst.b * inv), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(sa * 255f + dst.a * inv), 0, 255));
                    }
                }
            }
        }
    }
}
