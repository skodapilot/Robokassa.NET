using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
            params KeyValuePair<string, string>[] shpParams)
        {
            if (invId <= 0 || string.IsNullOrWhiteSpace(sumString))
                throw new InvalidCallbackRequest("OutSum or InvId is missing or invalid.");

            var invoiceId = invId.ToString(CultureInfo.InvariantCulture);
            var signatureParts = new List<string> { sumString, invoiceId, _secondPassword };

            if (shpParams != null)
            {
                signatureParts.AddRange(shpParams
                    .OrderBy(parameter => parameter.Key, StringComparer.Ordinal)
                    .Select(parameter => $"{parameter.Key}={parameter.Value}"));
            }

            var expected = RobokassaSignatureHash.Compute(string.Join(":", signatureParts), _hashAlgorithm);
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
