using System;
using System.Security.Cryptography;
using System.Text;

namespace VakaOdasi.Networking
{
    /// <summary>
    /// Oda şifrelerini düz metin saklamadan, loglamadan ve istemcilere dağıtmadan
    /// sunucu tarafında rastgele salt + PBKDF2-SHA256 ve sabit zamanlı karşılaştırma ile doğrular.
    /// </summary>
    public static class PasswordSecurity
    {
        private const int SaltSize = 16;
        private const int HashSize = 32;
        private const int Iterations = 12000;

        public static void CreateSaltedHash(string plainPassword, out string base64Salt, out string base64Hash)
        {
            if (string.IsNullOrEmpty(plainPassword))
            {
                base64Salt = string.Empty;
                base64Hash = string.Empty;
                return;
            }

            byte[] salt = new byte[SaltSize];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }

            byte[] hash = DerivePbkdf2(plainPassword, salt);
            base64Salt = Convert.ToBase64String(salt);
            base64Hash = Convert.ToBase64String(hash);
        }

        public static bool VerifyPassword(string plainPassword, string base64Salt, string base64Hash)
        {
            if (string.IsNullOrEmpty(base64Salt) || string.IsNullOrEmpty(base64Hash))
            {
                return string.IsNullOrEmpty(plainPassword);
            }

            if (string.IsNullOrEmpty(plainPassword))
            {
                return false;
            }

            byte[] salt;
            byte[] expectedHash;
            try
            {
                salt = Convert.FromBase64String(base64Salt);
                expectedHash = Convert.FromBase64String(base64Hash);
            }
            catch
            {
                return false;
            }

            byte[] actualHash = DerivePbkdf2(plainPassword, salt);
            return FixedTimeEquals(actualHash, expectedHash);
        }

        public static string GenerateSecureToken(int byteLength = 24)
        {
            byte[] buf = new byte[byteLength];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(buf);
            }

            StringBuilder sb = new StringBuilder(byteLength * 2);
            for (int i = 0; i < buf.Length; i++)
            {
                sb.Append(buf[i].ToString("x2"));
            }
            return sb.ToString();
        }

        private static byte[] DerivePbkdf2(string password, byte[] salt)
        {
            using (var pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256))
            {
                return pbkdf2.GetBytes(HashSize);
            }
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
            {
                return false;
            }

            int diff = 0;
            for (int i = 0; i < a.Length; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }
    }
}
