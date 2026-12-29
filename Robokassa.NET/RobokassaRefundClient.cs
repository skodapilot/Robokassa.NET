using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Robokassa.NET.Enums;
using Robokassa.NET.Exceptions;
using Robokassa.NET.Models;

namespace Robokassa.NET
{
    /// <summary>
    /// Клиент создания возвратов и получения их статуса в Robokassa.
    /// </summary>
    public sealed class RobokassaRefundClient
    {
        private const string Endpoint = "https://services.robokassa.ru/RefundService/Refund/";
        private static readonly JsonSerializerOptions RequestJson = new JsonSerializerOptions { IgnoreNullValues = true };
        private static readonly JsonSerializerOptions ResponseJson = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        private readonly HttpClient _httpClient;
        private readonly byte[] _signingKey;
        private readonly RobokassaRefundJwtAlgorithm _algorithm;

        /// <summary>
        /// Создаёт клиент для чтения статусов возвратов без пароля магазина.
        /// </summary>
        public RobokassaRefundClient(HttpClient httpClient)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        }

        /// <summary>
        /// Создаёт клиент с паролем № 3 магазина и отдельным алгоритмом JWT.
        /// </summary>
        public RobokassaRefundClient(HttpClient httpClient, string password3,
            RobokassaRefundJwtAlgorithm algorithm = RobokassaRefundJwtAlgorithm.Hs256) : this(httpClient)
        {
            if (string.IsNullOrWhiteSpace(password3))
                throw new ArgumentException("Robokassa password 3 is required.", nameof(password3));
            if (!Enum.IsDefined(typeof(RobokassaRefundJwtAlgorithm), algorithm))
                throw new ArgumentOutOfRangeException(nameof(algorithm));

            _signingKey = Encoding.UTF8.GetBytes(password3);
            _algorithm = algorithm;
        }

        /// <summary>
        /// Создаёт заявку и возвращает её идентификатор для проверки статуса.
        /// </summary>
        /// <exception cref="RobokassaRefundException">Robokassa отклонила запрос или идентификатор заявки отсутствует.</exception>
        public async Task<Guid> CreateRefundAsync(RobokassaRefundRequest refund,
            CancellationToken cancellationToken = default)
        {
            if (refund == null)
                throw new ArgumentNullException(nameof(refund));

            if (_signingKey == null)
                throw new InvalidOperationException("Robokassa password 3 is required to create a refund.");

            var token = CreateJwt(refund);
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint + "Create")
            {
                Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(token))
            };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);
            var result = await ReadResponseAsync(response, cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode || result?.Success != true ||
                !result.RequestId.HasValue || result.RequestId.Value == Guid.Empty)
            {
                throw new RobokassaRefundException("Robokassa did not return a valid refund request ID.",
                    response.StatusCode, result?.Message);
            }

            return result.RequestId.Value;
        }

        /// <summary>
        /// Получает статус заявки по идентификатору, возвращённому при её создании.
        /// </summary>
        /// <exception cref="RobokassaRefundException">Robokassa отклонила запрос или статус не соответствует заявке.</exception>
        public async Task<RobokassaRefundStatus> GetStateAsync(Guid requestId,
            CancellationToken cancellationToken = default)
        {
            if (requestId == Guid.Empty)
                throw new ArgumentException("Robokassa refund request ID is required.", nameof(requestId));

            using var request = new HttpRequestMessage(HttpMethod.Get, Endpoint + $"GetState?id={requestId:D}");
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
                cancellationToken).ConfigureAwait(false);
            var result = await ReadResponseAsync(response, cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode || result == null || result.Success == false ||
                result.RequestId != requestId || !result.Amount.HasValue || string.IsNullOrWhiteSpace(result.Label))
            {
                throw new RobokassaRefundException("Robokassa did not return a valid refund state.",
                    response.StatusCode, result?.Message);
            }

            return new RobokassaRefundStatus(requestId, result.Amount.Value, result.Label);
        }

        private string CreateJwt(RobokassaRefundRequest refund)
        {
            using HMAC hmac = _algorithm switch
            {
                RobokassaRefundJwtAlgorithm.Hs256 => new HMACSHA256(_signingKey),
                RobokassaRefundJwtAlgorithm.Hs384 => new HMACSHA384(_signingKey),
                RobokassaRefundJwtAlgorithm.Hs512 => new HMACSHA512(_signingKey),
                _ => throw new ArgumentOutOfRangeException(nameof(_algorithm))
            };
            var header = JsonSerializer.SerializeToUtf8Bytes(new { alg = _algorithm.ToString().ToUpperInvariant(), typ = "JWT" });
            var payload = JsonSerializer.SerializeToUtf8Bytes(refund, RequestJson);
            var signed = Base64Url.Encode(header) + "." + Base64Url.Encode(payload);
            return signed + "." + Base64Url.Encode(hmac.ComputeHash(Encoding.ASCII.GetBytes(signed)));
        }

        private static async Task<GatewayResponse> ReadResponseAsync(HttpResponseMessage response,
            CancellationToken cancellationToken)
        {
            if (response.Content == null)
                return null;

            try
            {
                using var body = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
                return await JsonSerializer.DeserializeAsync<GatewayResponse>(body, ResponseJson,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                throw new RobokassaRefundException("Robokassa returned an invalid refund response.", response.StatusCode);
            }
        }

        private sealed class GatewayResponse
        {
            public bool? Success { get; set; }
            public string Message { get; set; }
            public Guid? RequestId { get; set; }
            public decimal? Amount { get; set; }
            public string Label { get; set; }
        }
    }
}
