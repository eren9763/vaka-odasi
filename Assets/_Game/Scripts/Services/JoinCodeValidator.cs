using System.Text.RegularExpressions;
using VakaOdasi.Data;

namespace VakaOdasi.Services
{
    public static class JoinCodeValidator
    {
        // 6 karakterlik büyük harf/rakam oda kodu (ör. VK4829)
        private static readonly Regex CodePattern = new Regex("^[A-Z0-9]{6}$", RegexOptions.Compiled);

        public static JoinValidationResult Validate(string rawRoomCode, string rawPassword, bool requirePassword = false)
        {
            string code = (rawRoomCode ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code))
            {
                return new JoinValidationResult(false, JoinCodePreviewState.EmptyField, "Oda numarası boş bırakılamaz.");
            }

            if (!CodePattern.IsMatch(code))
            {
                return new JoinValidationResult(false, JoinCodePreviewState.InvalidFormat, "Oda numarası 6 haneli harf ve rakamdan oluşmalıdır (örn. VK4829).");
            }

            if (requirePassword && string.IsNullOrWhiteSpace(rawPassword))
            {
                return new JoinValidationResult(false, JoinCodePreviewState.EmptyField, "Özel oda için şifre gereklidir.");
            }

            return new JoinValidationResult(true, JoinCodePreviewState.None, "Biçim geçerli. Yerel prototipte canlı sunucu isteği gönderilmez.");
        }

        public static string GetPreviewStateMessage(JoinCodePreviewState state)
        {
            switch (state)
            {
                case JoinCodePreviewState.EmptyField:
                    return "Oda numarası boş bırakılamaz.";
                case JoinCodePreviewState.InvalidFormat:
                    return "Hatalı oda biçimi. 6 haneli harf/rakam girin (örn. VK4829).";
                case JoinCodePreviewState.RoomFull:
                    return "Oda dolu (6/6). Başka bir oda deneyin.";
                case JoinCodePreviewState.RoomExpired:
                    return "Bu odanın süresi dolmuş veya oda kapatılmış.";
                case JoinCodePreviewState.ConnectionError:
                    return "Sunucuya bağlanılamadı. Ağ bağlantınızı kontrol edin.";
                default:
                    return "Yerel prototip: canlı istek gönderilmez.";
            }
        }
    }
}
