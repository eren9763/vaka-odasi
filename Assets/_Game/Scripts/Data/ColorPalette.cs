using UnityEngine;

namespace VakaOdasi.Data
{
    public static class ColorPalette
    {
        public static readonly Color Charcoal = Hex("#171B1D");
        public static readonly Color CharcoalPanel = new Color(0.090f, 0.106f, 0.114f, 0.94f);
        public static readonly Color CharcoalElevated = Hex("#21272A");
        public static readonly Color OffWhite = Hex("#EFE7D5");
        public static readonly Color MutedOffWhite = new Color(0.937f, 0.906f, 0.835f, 0.72f);
        public static readonly Color PalePetrol = Hex("#315C5A");
        public static readonly Color Brass = Hex("#C39B62");
        public static readonly Color BrassDim = new Color(0.765f, 0.608f, 0.384f, 0.45f);
        public static readonly Color WarningBurgundy = Hex("#963F39");
        public static readonly Color BorderSubtle = new Color(0.937f, 0.906f, 0.835f, 0.16f);
        public static readonly Color DisabledSurface = new Color(0.18f, 0.20f, 0.21f, 0.65f);
        public static readonly Color DisabledText = new Color(0.937f, 0.906f, 0.835f, 0.38f);

        public static Color Hex(string hex)
        {
            if (ColorUtility.TryParseHtmlString(hex, out Color parsed))
            {
                return parsed;
            }
            return Color.magenta;
        }
    }
}
