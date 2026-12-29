using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Robokassa.NET.Enums;
using Robokassa.NET.Exceptions;

namespace Robokassa.NET
{
    /// <summary>
    /// Проверяет подпись уведомления ResultURL.
    /// </summary>
    public class RobokassaCallbackValidator : IRobokassaPaymentValidator
    {
        private readonly string _secondPassword;
        private readonly RobokassaHashAlgorithm _hashAlgorithm;

        /// <summary>
        /// Создаёт проверку подписи с паролем № 2 магазина.
        /// </summary>
        public RobokassaCallbackValidator(string password2) : this(password2, RobokassaHashAlgorithm.Md5)
        {
        }

        /// <summary>
        /// Создаёт проверку подписи с паролем № 2 и алгоритмом из настроек магазина.
        /// </summary>
        public RobokassaCallbackValidator(string password2, RobokassaHashAlgorithm hashAlgorithm)
        {
            if (string.IsNullOrWhiteSpace(password2))
                throw new ArgumentException("Robokassa password 2 is not configured.", nameof(password2));

            _secondPassword = password2;
            _hashAlgorithm = hashAlgorithm;
        }

        /// <inheritdoc />
        public void CheckResult(string sumString, int invId, string signatureValue,
            params KeyValuePair<string, string>[] shpParams) =>
            CheckResult(sumString, (long)invId, signatureValue, shpParams);

        /// <summary>
        /// Проверяет ResultURL для 64-разрядного номера счёта.
        /// </summary>
        public void CheckResult(string sumString, long invId, string signatureValue,
            params KeyValuePair<string, string>[] shpParams) =>
            CheckResult(sumString, invId.ToString(CultureInfo.InvariantCulture), signatureValue, shpParams);

        /// <summary>
        /// Проверяет ResultURL со строкой InvId из уведомления, сохраняя исходное представление числа.
        /// </summary>
        public void CheckResult(string sumString, string invId, string signatureValue,
            params KeyValuePair<string, string>[] shpParams) =>
            CheckCallback(sumString, invId, signatureValue, _secondPassword, _hashAlgorithm, shpParams);

        /// <summary>
        /// Проверяет подпись SuccessURL с паролем № 1 из настроек магазина.
        /// </summary>
        public static void CheckSuccess(RobokassaOptions options, string sumString, string invId,
            string signatureValue, params KeyValuePair<string, string>[] shpParams)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            if (string.IsNullOrWhiteSpace(options.Password1))
                throw new ArgumentException("Robokassa password 1 is not configured.", nameof(options));

            CheckCallback(sumString, invId, signatureValue, options.Password1, options.HashAlgorithm, shpParams);
        }

        private static void CheckCallback(string sumString, string invId, string signatureValue, string password,
            RobokassaHashAlgorithm algorithm, IEnumerable<KeyValuePair<string, string>> shpParams)
        {
            if (!long.TryParse(invId, NumberStyles.None, CultureInfo.InvariantCulture, out var invoice) ||
                invoice <= 0 || string.IsNullOrWhiteSpace(sumString))
                throw new InvalidCallbackRequest("OutSum or InvId is missing or invalid.");

            var expected = RobokassaPaymentSignature.CreateCallbackSignature(sumString, invId, password, algorithm, shpParams);
            if (signatureValue?.Length != expected.Length ||
                !CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(expected),
                    Encoding.ASCII.GetBytes(signatureValue.ToLowerInvariant())))
            {
                throw new InvalidSignatureException();
            }
        }
    }
}
