using System;
using System.Net;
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
        private readonly Uri _createEndpoint;
        private readonly Uri _stateEndpoint;
        private readonly byte[] _signingKey;
        private readonly RobokassaRefundJwtAlgorithm _algorithm;

        /// <summary>
        /// Создаёт клиент для чтения статусов возвратов без пароля магазина.
        /// </summary>
        public RobokassaRefundClient(HttpClient httpClient) :
            this(httpClient, new Uri(Endpoint + "Create"), new Uri(Endpoint + "GetState"))
        {
        }

        /// <summary>
        /// Создаёт клиент с паролем № 3 магазина и отдельным алгоритмом JWT.
        /// </summary>
        public RobokassaRefundClient(HttpClient httpClient, string password3,
            RobokassaRefundJwtAlgorithm algorithm = RobokassaRefundJwtAlgorithm.Hs256) :
            this(httpClient, new Uri(Endpoint + "Create"), new Uri(Endpoint + "GetState"), password3, algorithm)
        {
        }

        /// <summary>
        /// Создаёт клиент чтения статусов с настраиваемыми адресами API.
        /// </summary>
        public RobokassaRefundClient(HttpClient httpClient, Uri createEndpoint, Uri stateEndpoint)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _createEndpoint = RequireHttpEndpoint(createEndpoint, nameof(createEndpoint));
            _stateEndpoint = RequireHttpEndpoint(stateEndpoint, nameof(stateEndpoint));
        }

        /// <summary>
        /// Создаёт клиент с настраиваемыми адресами API и паролем № 3 магазина.
        /// </summary>
        public RobokassaRefundClient(HttpClient httpClient, Uri createEndpoint, Uri stateEndpoint, string password3,
            RobokassaRefundJwtAlgorithm algorithm = RobokassaRefundJwtAlgorithm.Hs256) :
            this(httpClient, createEndpoint, stateEndpoint)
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
            CancellationToken cancellationToken = default) =>
            (await CreateRefundWithResponseAsync(refund, cancellationToken).ConfigureAwait(false)).Value;

        /// <summary>
        /// Создаёт заявку и возвращает её идентификатор вместе с исходным ответом.
        /// </summary>
        public async Task<RobokassaRefundResponse<Guid>> CreateRefundWithResponseAsync(RobokassaRefundRequest refund,
            CancellationToken cancellationToken = default)
        {
            if (refund == null)
                throw new ArgumentNullException(nameof(refund));

            if (_signingKey == null)
                throw new InvalidOperationException("Robokassa password 3 is required to create a refund.");

            var token = CreateJwt(refund);
            using var request = new HttpRequestMessage(HttpMethod.Post, _createEndpoint)
            {
                Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(token))
            };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead,
                cancellationToken).ConfigureAwait(false);
            var body = await ReadBodyAsync(response).ConfigureAwait(false);
            var result = ParseResponse(body, response.StatusCode);

            if (!response.IsSuccessStatusCode || result?.Success != true ||
                !result.RequestId.HasValue || result.RequestId.Value == Guid.Empty)
            {
                throw new RobokassaRefundException("Robokassa did not return a valid refund request ID.",
                    response.StatusCode, body, result?.Message);
            }

            return new RobokassaRefundResponse<Guid>(result.RequestId.Value, response.StatusCode, body);
        }

        /// <summary>
        /// Получает статус заявки по идентификатору, возвращённому при её создании.
        /// </summary>
        /// <exception cref="RobokassaRefundException">Robokassa отклонила запрос или статус не соответствует заявке.</exception>
        public async Task<RobokassaRefundStatus> GetStateAsync(Guid requestId,
            CancellationToken cancellationToken = default) =>
            (await GetStateWithResponseAsync(requestId, cancellationToken).ConfigureAwait(false)).Value;

        /// <summary>
        /// Получает проверенный статус заявки вместе с исходным ответом.
        /// </summary>
        public async Task<RobokassaRefundResponse<RobokassaRefundStatus>> GetStateWithResponseAsync(Guid requestId,
            CancellationToken cancellationToken = default)
        {
            if (requestId == Guid.Empty)
                throw new ArgumentException("Robokassa refund request ID is required.", nameof(requestId));

            var endpoint = new UriBuilder(_stateEndpoint);
            var idParameter = $"id={requestId:D}";
            endpoint.Query = endpoint.Query.Length <= 1 ? idParameter : endpoint.Query.Substring(1) + "&" + idParameter;
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint.Uri);
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead,
                cancellationToken).ConfigureAwait(false);
            var body = await ReadBodyAsync(response).ConfigureAwait(false);
            var result = ParseResponse(body, response.StatusCode);

            if (!response.IsSuccessStatusCode || result == null || result.Success == false ||
                result.RequestId != requestId || !result.Amount.HasValue || string.IsNullOrWhiteSpace(result.Label))
            {
                throw new RobokassaRefundException("Robokassa did not return a valid refund state.",
                    response.StatusCode, body, result?.Message);
            }

            var status = new RobokassaRefundStatus(requestId, result.Amount.Value, result.Label);
            return new RobokassaRefundResponse<RobokassaRefundStatus>(status, response.StatusCode, body);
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

        private static Task<string> ReadBodyAsync(HttpResponseMessage response) =>
            response.Content?.ReadAsStringAsync() ?? Task.FromResult(string.Empty);

        private static GatewayResponse ParseResponse(string body, HttpStatusCode statusCode)
        {
            if (string.IsNullOrEmpty(body))
                return null;

            try
            {
                return JsonSerializer.Deserialize<GatewayResponse>(body, ResponseJson);
            }
            catch (JsonException)
            {
                throw new RobokassaRefundException("Robokassa returned an invalid refund response.", statusCode, body);
            }
        }

        private static Uri RequireHttpEndpoint(Uri endpoint, string parameterName)
        {
            if (endpoint == null || !endpoint.IsAbsoluteUri ||
                (endpoint.Scheme != Uri.UriSchemeHttps && endpoint.Scheme != Uri.UriSchemeHttp))
                throw new ArgumentException("Robokassa refund endpoint must be an absolute HTTP or HTTPS URL.", parameterName);

            return endpoint;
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
