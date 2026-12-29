using System;
using System.Security.Cryptography;
using System.Text;
using Robokassa.NET.Enums;

namespace Robokassa.NET
{
    /// <summary>
    /// Рассчитывает подписи Robokassa выбранным алгоритмом.
    /// </summary>
    internal static class RobokassaSignatureHash
    {
        /// <summary>
        /// Возвращает шестнадцатеричную подпись для строки в кодировке UTF-8.
        /// </summary>
        public static string Compute(string input, RobokassaHashAlgorithm algorithm)
        {
            using HashAlgorithm hash = algorithm switch
            {
                RobokassaHashAlgorithm.Md5 => MD5.Create(),
                RobokassaHashAlgorithm.Sha1 => SHA1.Create(),
                RobokassaHashAlgorithm.Sha256 => SHA256.Create(),
                RobokassaHashAlgorithm.Sha384 => SHA384.Create(),
                RobokassaHashAlgorithm.Sha512 => SHA512.Create(),
                _ => throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, "Unsupported Robokassa hash algorithm.")
            };

            var signature = hash.ComputeHash(Encoding.UTF8.GetBytes(input));
            return BitConverter.ToString(signature).Replace("-", string.Empty).ToLowerInvariant();
        }
    }
}
