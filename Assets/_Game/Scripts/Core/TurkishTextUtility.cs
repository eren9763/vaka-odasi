namespace VakaOdasi.Core
{
    public static class TurkishTextUtility
    {
        public const string RequiredTurkishGlyphs = "I ı İ i Ş ş Ğ ğ Ç ç Ö ö Ü ü";

        public static bool ContainsAllRequiredGlyphs(string sample)
        {
            if (string.IsNullOrEmpty(sample))
            {
                return false;
            }

            string[] required = { "I", "ı", "İ", "i", "Ş", "ş", "Ğ", "ğ", "Ç", "ç", "Ö", "ö", "Ü", "ü" };
            for (int i = 0; i < required.Length; i++)
            {
                if (!sample.Contains(required[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
