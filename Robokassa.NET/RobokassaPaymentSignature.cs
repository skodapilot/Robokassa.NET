using System;
using System.Collections.Generic;
using System.Linq;
using Robokassa.NET.Enums;

namespace Robokassa.NET
{
    /// <summary>
    /// Составляет подписи для запросов оплаты и входящих уведомлений Robokassa.
    /// </summary>
    public static class RobokassaPaymentSignature
    {
        private static readonly string[] ModifierOrder =
        {
            "Receipt", "StepByStep", "ResultUrl2", "SuccessUrl2", "SuccessUrl2Method",
            "FailUrl2", "FailUrl2Method", "Token"
        };

        /// <summary>
        /// Подписывает поля запроса оплаты. Сумма, номер счёта и значения модификаторов
        /// передаются в том виде, в котором они должны участвовать в подписи.
        /// </summary>
        public static string CreateStartSignature(string shopName, string amount, string invoiceId, string password1,
            RobokassaHashAlgorithm algorithm = RobokassaHashAlgorithm.Md5,
            IReadOnlyDictionary<string, string> modifiers = null,
            IEnumerable<KeyValuePair<string, string>> shpParameters = null)
        {
            var parts = new List<string>
            {
                RequireValue(shopName, nameof(shopName)),
                RequireValue(amount, nameof(amount)),
                invoiceId ?? string.Empty
            };
            foreach (var name in ModifierOrder)
            {
                if (modifiers != null && modifiers.TryGetValue(name, out var value) && !string.IsNullOrEmpty(value))
                    parts.Add(value);
            }

            parts.Add(RequireValue(password1, nameof(password1)));
            AppendShpParameters(parts, shpParameters);
            return RobokassaSignatureHash.Compute(string.Join(":", parts), algorithm);
        }

        /// <summary>
        /// Подписывает исходные OutSum, InvId и Shp_* с паролем № 2 для ResultURL
        /// или с паролем № 1 для SuccessURL.
        /// </summary>
        public static string CreateCallbackSignature(string amount, string invoiceId, string password,
            RobokassaHashAlgorithm algorithm = RobokassaHashAlgorithm.Md5,
            IEnumerable<KeyValuePair<string, string>> shpParameters = null)
        {
            var parts = new List<string>
            {
                RequireValue(amount, nameof(amount)),
                RequireValue(invoiceId, nameof(invoiceId)),
                RequireValue(password, nameof(password))
            };
            AppendShpParameters(parts, shpParameters);
            return RobokassaSignatureHash.Compute(string.Join(":", parts), algorithm);
        }

        private static void AppendShpParameters(List<string> parts, IEnumerable<KeyValuePair<string, string>> parameters)
        {
            if (parameters != null)
                parts.AddRange(parameters.OrderBy(parameter => parameter.Key, StringComparer.Ordinal)
                    .Select(parameter => $"{parameter.Key}={parameter.Value}"));
        }

        private static string RequireValue(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("A Robokassa signature field is missing.", parameterName);

            return value;
        }
    }
}
