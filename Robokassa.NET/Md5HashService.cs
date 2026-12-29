using System.Security.Cryptography;
using System.Text;

namespace Robokassa.NET
{
    /// <summary>
    /// Рассчитывает MD5 для настроенных на этот алгоритм магазинов.
    /// </summary>
    internal static class Md5HashService
    {
        /// <summary>
        /// Возвращает шестнадцатеричную подпись для строки в кодировке UTF-8.
        /// </summary>
        public static string GenerateMd5Hash(string stringToHash)
        {
            using var md5 = MD5.Create();
            var signature = md5.ComputeHash(Encoding.UTF8.GetBytes(stringToHash));

            var result = new StringBuilder(signature.Length * 2);
            foreach (var value in signature)
                result.AppendFormat("{0:x2}", value);

            return result.ToString();
        }
    }
}
