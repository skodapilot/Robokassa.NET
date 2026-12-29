using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Robokassa.NET.Exceptions;
using Robokassa.NET.Models;

namespace Robokassa.NET
{
    /// <summary>
    /// Проверяет подпись уведомления ResultUrl2 по доверенному сертификату Robokassa.
    /// </summary>
    public static class RobokassaResultUrl2Validator
    {
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        /// <summary>
        /// Проверяет компактный JWS и возвращает данные операции для указанного магазина.
        /// </summary>
        /// <exception cref="InvalidCallbackRequest">Уведомление имеет неподдерживаемый формат или относится к другому магазину.</exception>
        /// <exception cref="InvalidSignatureException">Подпись не соответствует доверенному сертификату.</exception>
        public static RobokassaResultUrl2Notification Validate(string compactJws, X509Certificate2 certificate,
            string expectedShop)
        {
            if (string.IsNullOrWhiteSpace(expectedShop))
                throw new ArgumentException("Expected Robokassa shop is required.", nameof(expectedShop));

            try
            {
                using var payloadJson = JsonDocument.Parse(VerifySignature(compactJws, certificate));
                return ReadNotification(payloadJson.RootElement, expectedShop);
            }
            catch (JsonException)
            {
                throw new InvalidCallbackRequest("ResultUrl2 contains invalid JSON.");
            }
        }

        /// <summary>
        /// Проверяет подпись compact JWS и возвращает подписанный текст для собственного разбора.
        /// Магазин, счёт и сумму нужно проверить перед обработкой уведомления.
        /// </summary>
        /// <exception cref="InvalidCallbackRequest">Формат JWS или алгоритм подписи не поддерживается.</exception>
        /// <exception cref="InvalidSignatureException">Подпись не соответствует доверенному сертификату.</exception>
        public static string VerifySignature(string compactJws, X509Certificate2 certificate)
        {
            if (certificate == null)
                throw new ArgumentNullException(nameof(certificate));

            if (string.IsNullOrWhiteSpace(compactJws))
                throw new InvalidCallbackRequest("ResultUrl2 JWS is missing.");

            var segments = compactJws.Trim().Split(new[] { '.' }, 4);
            if (segments.Length != 3 || segments[0].Length == 0 || segments[1].Length == 0 || segments[2].Length == 0)
                throw new InvalidCallbackRequest("ResultUrl2 requires a signed compact JWS.");

            try
            {
                using var headerJson = JsonDocument.Parse(Base64Url.Decode(segments[0]));
                var header = ReadObject(headerJson.RootElement, StringComparer.Ordinal);
                if (header.ContainsKey("crit") ||
                    (header.TryGetValue("b64", out var encodedPayload) && encodedPayload.ValueKind != JsonValueKind.True))
                {
                    throw new InvalidCallbackRequest("ResultUrl2 JWS uses unsupported critical parameters.");
                }

                var algorithm = ReadString(header, "alg") switch
                {
                    "RS256" => HashAlgorithmName.SHA256,
                    "RS384" => HashAlgorithmName.SHA384,
                    "RS512" => HashAlgorithmName.SHA512,
                    _ => throw new InvalidCallbackRequest("ResultUrl2 JWS uses an unsupported signature algorithm.")
                };

                var payloadBytes = Base64Url.Decode(segments[1]);
                var signedBytes = Encoding.ASCII.GetBytes(segments[0] + "." + segments[1]);
                var signature = Base64Url.Decode(segments[2]);
                using var rsa = certificate.GetRSAPublicKey();
                if (rsa == null)
                    throw new ArgumentException("The ResultUrl2 certificate must contain an RSA public key.", nameof(certificate));

                if (signature.Length != (rsa.KeySize + 7) / 8 ||
                    !rsa.VerifyData(signedBytes, signature, algorithm, RSASignaturePadding.Pkcs1))
                    throw new InvalidSignatureException();

                return StrictUtf8.GetString(payloadBytes);
            }
            catch (Exception exception) when (exception is JsonException || exception is FormatException ||
                exception is InvalidOperationException || exception is DecoderFallbackException)
            {
                throw new InvalidCallbackRequest("ResultUrl2 JWS contains invalid Base64Url or JSON.");
            }
        }

        private static RobokassaResultUrl2Notification ReadNotification(JsonElement root, string expectedShop)
        {
            var fields = ReadObject(root, StringComparer.OrdinalIgnoreCase);
            if (fields.TryGetValue("data", out var data))
                fields = ReadObject(data, StringComparer.OrdinalIgnoreCase);

            var shop = ReadString(fields, "shop");
            if (!string.Equals(shop, expectedShop, StringComparison.Ordinal))
                throw new InvalidCallbackRequest("ResultUrl2 shop does not match the configured shop.");

            if (!fields.TryGetValue("invId", out var invoice) ||
                !long.TryParse(ReadNumber(invoice), NumberStyles.None, CultureInfo.InvariantCulture, out var invoiceId) ||
                invoiceId <= 0)
            {
                throw new InvalidCallbackRequest("ResultUrl2 invoice ID is missing or invalid.");
            }

            var opKey = ReadString(fields, "opKey");
            if (string.IsNullOrWhiteSpace(opKey))
                throw new InvalidCallbackRequest("ResultUrl2 operation key is missing.");

            return new RobokassaResultUrl2Notification(shop, invoiceId, opKey,
                ReadString(fields, "state"), ReadString(fields, "paymentMethod"),
                ReadAmount(fields, "OutSum"), ReadAmount(fields, "IncSum"));
        }

        private static Dictionary<string, JsonElement> ReadObject(JsonElement element, StringComparer comparer)
        {
            if (element.ValueKind != JsonValueKind.Object)
                throw new InvalidCallbackRequest("ResultUrl2 JWS requires JSON objects.");

            var fields = new Dictionary<string, JsonElement>(comparer);
            foreach (var field in element.EnumerateObject())
            {
                if (!fields.TryAdd(field.Name, field.Value))
                    throw new InvalidCallbackRequest("ResultUrl2 JWS contains duplicate fields.");
            }

            return fields;
        }

        private static string ReadString(Dictionary<string, JsonElement> fields, string name)
        {
            if (!fields.TryGetValue(name, out var value) || value.ValueKind == JsonValueKind.Null)
                return null;

            if (value.ValueKind != JsonValueKind.String)
                throw new InvalidCallbackRequest("ResultUrl2 contains an invalid text field.");

            return value.GetString();
        }

        private static decimal? ReadAmount(Dictionary<string, JsonElement> fields, string name)
        {
            if (!fields.TryGetValue(name, out var amount) || amount.ValueKind == JsonValueKind.Null)
                return null;

            if (decimal.TryParse(ReadNumber(amount), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
                return value;

            throw new InvalidCallbackRequest("ResultUrl2 contains an invalid amount.");
        }

        private static string ReadNumber(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }
}
