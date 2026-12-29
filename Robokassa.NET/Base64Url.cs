using System;

namespace Robokassa.NET
{
    /// <summary>
    /// Кодирует двоичные сегменты JWS и JWT в формате Base64Url без заполнителей.
    /// </summary>
    internal static class Base64Url
    {
        /// <summary>
        /// Кодирует сегмент компактного токена.
        /// </summary>
        internal static string Encode(byte[] data) =>
            Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        /// <summary>
        /// Декодирует сегмент компактного токена.
        /// </summary>
        internal static byte[] Decode(string value)
        {
            foreach (var character in value)
            {
                if (!(character >= 'A' && character <= 'Z') &&
                    !(character >= 'a' && character <= 'z') &&
                    !(character >= '0' && character <= '9') &&
                    character != '-' && character != '_')
                {
                    throw new FormatException("Invalid Base64Url segment.");
                }
            }

            var base64 = value.Replace('-', '+').Replace('_', '/');
            return Convert.FromBase64String(base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '='));
        }
    }
}
