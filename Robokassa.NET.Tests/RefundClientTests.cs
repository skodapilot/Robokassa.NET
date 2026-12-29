using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Robokassa.NET.Enums;
using Robokassa.NET.Exceptions;
using Robokassa.NET.Models;
using Xunit;

namespace Robokassa.NET.Tests;

/// <summary>
/// Проверяет HTTP-контракт возвратов без запросов к платёжной системе.
/// </summary>
public sealed class RefundClientTests
{
    private static readonly Guid RequestId = Guid.Parse("a11a44a4-4a44-4444-8444-400000000001");
    private const string Password3 = "synthetic-refund-key-№3";
    private const string OperationKey = "synthetic-operation-42";

    /// <summary>
    /// Полный возврат отправляет JWT как JSON-строку без необязательной суммы или состава чека.
    /// </summary>
    [Fact]
    public async Task SendsFullRefundAsJsonStringUsingHs256ByDefault()
    {
        using var handler = new Gateway(async (request, cancellationToken) =>
        {
            using var payload = await ReadSignedRequestAsync(request, "HS256", cancellationToken);
            Assert.Equal(OperationKey, payload.RootElement.GetProperty("OpKey").GetString());
            Assert.False(payload.RootElement.TryGetProperty("RefundSum", out _));
            Assert.False(payload.RootElement.TryGetProperty("InvoiceItems", out _));

            return Reply($$"""{"success":true,"requestId":"{{RequestId:D}}","message":null}""");
        });
        using var http = new HttpClient(handler);
        var client = new RobokassaRefundClient(http, Password3);

        Assert.Equal(RequestId, await client.CreateRefundAsync(new RobokassaRefundRequest(OperationKey)));
        Assert.Equal(1, handler.Calls);
    }

    /// <summary>
    /// Частичный возврат включает сумму и позиции чека в JWT.
    /// </summary>
    [Theory]
    [InlineData(RobokassaRefundJwtAlgorithm.Hs384, "HS384")]
    [InlineData(RobokassaRefundJwtAlgorithm.Hs512, "HS512")]
    public async Task SendsPartialRefundWithInvoiceItems(RobokassaRefundJwtAlgorithm algorithm, string algorithmName)
    {
        using var handler = new Gateway(async (request, cancellationToken) =>
        {
            using var payload = await ReadSignedRequestAsync(request, algorithmName, cancellationToken);
            Assert.Equal(15.75m, payload.RootElement.GetProperty("RefundSum").GetDecimal());
            var item = payload.RootElement.GetProperty("InvoiceItems")[0];
            Assert.Equal("Тестовая услуга", item.GetProperty("Name").GetString());
            Assert.Equal(1.5m, item.GetProperty("Quantity").GetDecimal());
            Assert.Equal(10.50m, item.GetProperty("Cost").GetDecimal());
            Assert.Equal("none", item.GetProperty("Tax").GetString());
            Assert.Equal("full_payment", item.GetProperty("PaymentMethod").GetString());
            Assert.Equal("service", item.GetProperty("PaymentObject").GetString());

            return Reply($$"""{"success":true,"requestId":"{{RequestId:D}}"}""");
        });
        using var http = new HttpClient(handler);
        var client = new RobokassaRefundClient(http, Password3, algorithm);
        var refund = new RobokassaRefundRequest(OperationKey, 15.75m,
            [new RobokassaRefundInvoiceItem("Тестовая услуга", 1.5m, 10.50m, "none", "full_payment", "service")]);

        Assert.Equal(RequestId, await client.CreateRefundAsync(refund));
        Assert.Equal(1, handler.Calls);
    }

    /// <summary>
    /// Статус запрашивается по RequestId через GET без пароля магазина.
    /// </summary>
    [Theory]
    [InlineData("processing")]
    [InlineData("finished")]
    [InlineData("canceled")]
    [InlineData("future-status")]
    public async Task GetsStateWithoutCredentials(string label)
    {
        using var handler = new Gateway((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal($"https://services.robokassa.ru/RefundService/Refund/GetState?id={RequestId:D}",
                request.RequestUri!.AbsoluteUri);
            Assert.Null(request.Headers.Authorization);
            Assert.Null(request.Content);

            return Task.FromResult(Reply($$"""{"requestId":"{{RequestId:D}}","amount":42.50,"label":"{{label}}"}"""));
        });
        using var http = new HttpClient(handler);
        var client = new RobokassaRefundClient(http);

        var status = await client.GetStateAsync(RequestId);

        Assert.Equal(RequestId, status.RequestId);
        Assert.Equal(42.50m, status.Amount);
        Assert.Equal(label, status.Label);
    }

    /// <summary>
    /// Прикладной отказ, даже с HTTP 200, не считается созданной заявкой.
    /// </summary>
    [Fact]
    public async Task RejectsGatewayFailureAndDoesNotRetry()
    {
        using var handler = new Gateway((_, _) =>
            Task.FromResult(Reply("""{"success":false,"message":"NotEnoughOperationFunds","requestId":null}""")));
        using var http = new HttpClient(handler);
        var client = new RobokassaRefundClient(http, Password3);

        var error = await Assert.ThrowsAsync<RobokassaRefundException>(() =>
            client.CreateRefundAsync(new RobokassaRefundRequest(OperationKey)));

        Assert.Equal(HttpStatusCode.OK, error.StatusCode);
        Assert.Equal("NotEnoughOperationFunds", error.GatewayMessage);
        Assert.Equal(1, handler.Calls);
    }

    /// <summary>
    /// Отказ в чтении, неполный ответ и статус чужой заявки отклоняются.
    /// </summary>
    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "{\"message\":\"Unknown request\"}", "Unknown request")]
    [InlineData(HttpStatusCode.BadGateway, "<html>Unavailable</html>", null)]
    [InlineData(HttpStatusCode.OK, "{\"requestId\":\"a11a44a4-4a44-4444-8444-400000000002\",\"amount\":2,\"label\":\"finished\"}", null)]
    [InlineData(HttpStatusCode.OK, "{\"requestId\":\"a11a44a4-4a44-4444-8444-400000000001\",\"label\":\"finished\"}", null)]
    public async Task RejectsInvalidState(HttpStatusCode status, string body, string? message)
    {
        using var handler = new Gateway((_, _) => Task.FromResult(Reply(body, status)));
        using var http = new HttpClient(handler);
        var client = new RobokassaRefundClient(http);

        var error = await Assert.ThrowsAsync<RobokassaRefundException>(() => client.GetStateAsync(RequestId));

        Assert.Equal(status, error.StatusCode);
        Assert.Equal(message, error.GatewayMessage);
        Assert.Equal(body, error.ResponseBody);
    }

    /// <summary>
    /// Клиент использует переданные адреса API и возвращает исходное тело для аудита.
    /// </summary>
    [Fact]
    public async Task RetainsResponseBodyAndUsesConfiguredEndpoints()
    {
        var createUri = new Uri("https://gateway.test/refunds/create?store=example");
        var stateUri = new Uri("https://gateway.test/refunds/state?store=example");
        var createBody = $$"""{"success":true,"requestId":"{{RequestId:D}}","auditField":123}""";
        var stateBody = $$"""{"requestId":"{{RequestId:D}}","amount":42.50,"label":"finished","auditField":456}""";
        using var handler = new Gateway((request, _) =>
        {
            if (request.Method == HttpMethod.Post)
            {
                Assert.Equal(createUri, request.RequestUri);
                return Task.FromResult(Reply(createBody, HttpStatusCode.Created));
            }

            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal($"{stateUri.AbsoluteUri}&id={RequestId:D}", request.RequestUri!.AbsoluteUri);
            return Task.FromResult(Reply(stateBody));
        });
        using var http = new HttpClient(handler);
        var client = new RobokassaRefundClient(http, createUri, stateUri, Password3);

        var create = await client.CreateRefundWithResponseAsync(new RobokassaRefundRequest(OperationKey));
        var state = await client.GetStateWithResponseAsync(create.Value);

        Assert.Equal(RequestId, create.Value);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal(createBody, create.ResponseBody);
        Assert.Equal("finished", state.Value.Label);
        Assert.Equal(HttpStatusCode.OK, state.StatusCode);
        Assert.Equal(stateBody, state.ResponseBody);
        Assert.Equal(2, handler.Calls);
    }

    /// <summary>
    /// Создание возврата прерывается по переданному токену и не повторяется.
    /// </summary>
    [Fact]
    public async Task HonorsCancellationWithoutResendingTheRequest()
    {
        using var cancellation = new CancellationTokenSource();
        using var handler = new Gateway(async (_, token) =>
        {
            cancellation.Cancel();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return Reply("{}");
        });
        using var http = new HttpClient(handler);
        var client = new RobokassaRefundClient(http, Password3);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.CreateRefundAsync(new RobokassaRefundRequest(OperationKey), cancellation.Token));

        Assert.Equal(1, handler.Calls);
    }

    /// <summary>
    /// Клиент для чтения статусов не отправляет запрос на возврат без пароля № 3.
    /// </summary>
    [Fact]
    public async Task StatusOnlyClientCannotCreateARefund()
    {
        using var handler = new Gateway((_, _) => Task.FromResult(Reply("{}")));
        using var http = new HttpClient(handler);
        var client = new RobokassaRefundClient(http);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.CreateRefundAsync(new RobokassaRefundRequest(OperationKey)));

        Assert.Equal(0, handler.Calls);
    }

    private static async Task<JsonDocument> ReadSignedRequestAsync(HttpRequestMessage request, string algorithm,
        CancellationToken cancellationToken)
    {
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://services.robokassa.ru/RefundService/Refund/Create", request.RequestUri!.AbsoluteUri);
        Assert.Equal("application/json", request.Content!.Headers.ContentType?.ToString());
        var json = await request.Content.ReadAsStringAsync(cancellationToken);
        var token = JsonSerializer.Deserialize<string>(json);
        Assert.NotNull(token);
        var segments = token.Split('.');
        Assert.Equal(3, segments.Length);
        using var header = JsonDocument.Parse(WebEncoders.Base64UrlDecode(segments[0]));
        Assert.Equal(algorithm, header.RootElement.GetProperty("alg").GetString());
        Assert.Equal("JWT", header.RootElement.GetProperty("typ").GetString());

        var key = Encoding.UTF8.GetBytes(Password3);
        var signed = Encoding.ASCII.GetBytes(segments[0] + "." + segments[1]);
        var signature = algorithm switch
        {
            "HS256" => HMACSHA256.HashData(key, signed),
            "HS384" => HMACSHA384.HashData(key, signed),
            "HS512" => HMACSHA512.HashData(key, signed),
            _ => throw new ArgumentOutOfRangeException(nameof(algorithm))
        };
        Assert.Equal(signature, WebEncoders.Base64UrlDecode(segments[2]));
        return JsonDocument.Parse(WebEncoders.Base64UrlDecode(segments[1]));
    }

    private static HttpResponseMessage Reply(string body, HttpStatusCode statusCode = HttpStatusCode.OK) => new(statusCode)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    private sealed class Gateway(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return send(request, cancellationToken);
        }
    }
}
