using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Robokassa.NET.Example;
using Xunit;

namespace Robokassa.NET.Tests;

/// <summary>
/// Проверяет ResultURL через HTTP и фактическую обработку заказа в примере.
/// </summary>
public sealed class ResultUrlTests
{
    private const string Password2 = "resulturl-test-password";

    /// <summary>
    /// Уведомление без Shp_* принимается с исходным представлением суммы.
    /// </summary>
    [Fact]
    public async Task AcceptsCallbackWithoutShpParameters()
    {
        using var app = new ExampleFactory();
        using var client = CreateClient(app);

        using var response = await PostResultAsync(client, "1000.000000", Sign($"1000.000000:123:{Password2}"));

        await AssertAcceptedAsync(response);
        Assert.Equal(1, app.PaymentLog.AcceptedCount);
    }

    /// <summary>
    /// Проверяются только полученные Shp_* в порядке ключей.
    /// </summary>
    [Fact]
    public async Task AcceptsReceivedShpParametersInOrdinalOrder()
    {
        using var app = new ExampleFactory();
        using var client = CreateClient(app);
        var signature = Sign($"1000.00:123:{Password2}:Shp_Z=Вася:Shp_a=17");

        using var response = await PostResultAsync(client, "1000.00", signature,
            new("Shp_a", "17"), new("Shp_Z", "Вася"), new("PaymentMethod", "BankCard"));

        await AssertAcceptedAsync(response);
        Assert.Equal(1, app.PaymentLog.AcceptedCount);
    }

    /// <summary>
    /// Уведомление с неверной подписью отклоняется без подтверждения заказа.
    /// </summary>
    [Fact]
    public async Task RejectsInvalidSignature()
    {
        using var app = new ExampleFactory();
        using var client = CreateClient(app);
        var signature = Sign("1000.00:123:wrong-password");

        using var response = await PostResultAsync(client, "1000.00", signature);

        await AssertRejectedAsync(response);
        Assert.Equal(0, app.PaymentLog.AcceptedCount);
    }

    /// <summary>
    /// Корректная подпись не заменяет сверку суммы с заказом.
    /// </summary>
    [Fact]
    public async Task RejectsSignedCallbackWithDifferentAmount()
    {
        using var app = new ExampleFactory();
        using var client = CreateClient(app);

        using var rejected = await PostResultAsync(client, "999.99", Sign($"999.99:123:{Password2}"));
        await AssertRejectedAsync(rejected);
        Assert.Equal(0, app.PaymentLog.AcceptedCount);

        using var accepted = await PostResultAsync(client, "1000.00", Sign($"1000.00:123:{Password2}"));
        await AssertAcceptedAsync(accepted);
        Assert.Equal(1, app.PaymentLog.AcceptedCount);
    }

    /// <summary>
    /// Повторные, в том числе параллельные, уведомления подтверждаются без повторной обработки.
    /// </summary>
    [Fact]
    public async Task AcknowledgesRepeatedCallbacksAndAcceptsPaymentOnce()
    {
        using var app = new ExampleFactory();
        using var client = CreateClient(app);
        var signature = Sign($"1000.00:123:{Password2}");

        var responses = await Task.WhenAll(
            PostResultAsync(client, "1000.00", signature),
            PostResultAsync(client, "1000.00", signature));

        using var first = responses[0];
        using var second = responses[1];
        await AssertAcceptedAsync(first);
        await AssertAcceptedAsync(second);
        Assert.Equal(1, app.PaymentLog.AcceptedCount);
    }

    /// <summary>
    /// Пример отдаёт POST-форму для оплаты чека и проверяет callback выбранным алгоритмом.
    /// </summary>
    [Fact]
    public async Task ExampleUsesConfiguredSha256ForCheckoutAndResultUrl()
    {
        using var app = new ExampleFactory("SHA256");
        using var client = CreateClient(app);

        var page = await client.GetStringAsync("/");
        Assert.Contains("<form method=\"post\" action=\"https://auth.robokassa.ru/Merchant/Index.aspx\">", page);
        var receiptField = System.Text.RegularExpressions.Regex.Match(page, "name=\"Receipt\" value=\"([^\"]+)\"");
        Assert.True(receiptField.Success);
        var encodedReceipt = WebUtility.HtmlDecode(receiptField.Groups[1].Value);
        var paymentSignature = Sha256($"test-shop:1000.00:123:{encodedReceipt}:payment-link-test-password");
        Assert.Contains($"name=\"SignatureValue\" value=\"{paymentSignature.ToLowerInvariant()}\"", page);

        using var wrong = await PostResultAsync(client, "1000.00", Sign($"1000.00:123:{Password2}"));
        await AssertRejectedAsync(wrong);
        using var valid = await PostResultAsync(client, "1000.00", Sha256($"1000.00:123:{Password2}"));
        await AssertAcceptedAsync(valid);
        Assert.Equal(1, app.PaymentLog.AcceptedCount);
    }

    private static HttpClient CreateClient(ExampleFactory app) =>
        app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    private static async Task<HttpResponseMessage> PostResultAsync(HttpClient client, string outSum, string signature,
        params KeyValuePair<string, string>[] additionalParameters)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("OutSum", outSum),
            new("InvId", "123"),
            new("SignatureValue", signature)
        };
        fields.AddRange(additionalParameters);

        using var form = new FormUrlEncodedContent(fields);
        return await client.PostAsync("/paymentResult", form);
    }

    private static string Sign(string input) => Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(input)));

    private static string Sha256(string input) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)));

    private static async Task AssertAcceptedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("OK123", await response.Content.ReadAsStringAsync());
    }

    private static async Task AssertRejectedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("OK123", await response.Content.ReadAsStringAsync());
    }

    private sealed class ExampleFactory(string? hashAlgorithm = null) : WebApplicationFactory<Program>
    {
        public PaymentLog PaymentLog { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("RobokassaOptions:ShopName", "test-shop");
            builder.UseSetting("RobokassaOptions:Password1", "payment-link-test-password");
            builder.UseSetting("RobokassaOptions:Password2", Password2);
            if (hashAlgorithm != null)
                builder.UseSetting("RobokassaOptions:HashAlgorithm", hashAlgorithm);

            builder.ConfigureLogging(logging => logging.AddProvider(PaymentLog));
        }
    }

    private sealed class PaymentLog : ILoggerProvider, ILogger
    {
        private int _acceptedCount;

        public int AcceptedCount => Volatile.Read(ref _acceptedCount);

        public ILogger CreateLogger(string categoryName) =>
            categoryName == typeof(PaymentProcessor).FullName ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                Interlocked.Increment(ref _acceptedCount);
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public void Dispose()
        {
        }
    }
}
