using System.Security.Cryptography;
using System.Text;

namespace SWWebAPI.Handler
{
    public class PasswordGenerator
    {
        private const string LowercaseChars = "abcdefghijklmnopqrstuvwxyz";
        private const string UppercaseChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string DigitChars = "0123456789";
        private const string SpecialChars = "!@#$%^&*()_+-=[]{}|;:,.<>?";

        /// <summary>
        /// Generates a random password with specified length and character set options.
        /// </summary>
        /// <param name="length">Password length (default: 12)</param>
        /// <param name="includeLowercase">Include lowercase letters</param>
        /// <param name="includeUppercase">Include uppercase letters</param>
        /// <param name="includeDigits">Include digits</param>
        /// <param name="includeSpecial">Include special characters</param>
        /// <returns>Generated password</returns>
        public static string GeneratePassword(
            int length = 12,
            bool includeLowercase = true,
            bool includeUppercase = true,
            bool includeDigits = true,
            bool includeSpecial = true)
        {
            if (length < 4)
                throw new ArgumentException("Password length must be at least 4 characters.");

            var availableChars = new StringBuilder();

            if (includeLowercase)
                availableChars.Append(LowercaseChars);
            if (includeUppercase)
                availableChars.Append(UppercaseChars);
            if (includeDigits)
                availableChars.Append(DigitChars);
            if (includeSpecial)
                availableChars.Append(SpecialChars);

            if (availableChars.Length == 0)
                throw new ArgumentException("At least one character set must be selected.");

            var password = new StringBuilder();
            using (var rng = new RNGCryptoServiceProvider())
            {
                byte[] tokenBuffer = new byte[1];
                for (int i = 0; i < length; i++)
                {
                    rng.GetBytes(tokenBuffer);
                    int index = tokenBuffer[0] % availableChars.Length;
                    password.Append(availableChars[index]);
                }
            }

            return password.ToString();
        }

        /// <summary>
        /// Generates a strong password with all character types (recommended for security).
        /// </summary>
        /// <param name="length">Password length (default: 16)</param>
        /// <returns>Generated strong password</returns>
        public static string GenerateStrongPassword(int length = 16)
        {
            return GeneratePassword(length, true, true, true, true);
        }
    }
}
