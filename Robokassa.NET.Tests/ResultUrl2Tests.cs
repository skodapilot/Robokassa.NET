using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Robokassa.NET.Enums;
using Robokassa.NET.Exceptions;
using Robokassa.NET.Models;
using Xunit;

namespace Robokassa.NET.Tests;

/// <summary>
/// Проверяет ResultUrl2 по локальному сертификату и конфигурацию callback при запуске оплаты.
/// </summary>
public sealed class ResultUrl2Tests
{
    private const string Shop = "synthetic-shop";
    private const string Payload = """
        {"header":{"type":"PaymentStateNotification"},"data":{"shop":"synthetic-shop","opKey":"operation-42","invId":"3000000042","paymentMethod":"BankCard","incSum":"42.50","state":"OK"}}
        """;

    /// <summary>
    /// Подписанное уведомление содержит идентификатор операции и данные счёта.
    /// </summary>
    [Theory]
    [InlineData("RS256")]
    [InlineData("RS384")]
    [InlineData("RS512")]
    public void ReadsOfficialNestedPayload(string algorithm)
    {
        using var key = RSA.Create(2048);
        using var certificate = CreateCertificate(key);
        var token = Sign(key, Payload, algorithm);

        var notice = RobokassaResultUrl2Validator.Validate(token, certificate, Shop);

        Assert.Equal(Shop, notice.Shop);
        Assert.Equal("operation-42", notice.OpKey);
        Assert.Equal(3000000042L, notice.InvoiceId);
        Assert.Equal(42.50m, notice.IncSum);
        Assert.Null(notice.OutSum);
        Assert.Equal("BankCard", notice.PaymentMethod);
        Assert.Equal("OK", notice.State);
    }

    /// <summary>
    /// Плоский payload и числовые поля сохраняются без потери значений.
    /// </summary>
    [Fact]
    public void ReadsFlatPayloadAndKeepsAmountsSeparate()
    {
        using var key = RSA.Create(2048);
        using var certificate = CreateCertificate(key);
        var token = Sign(key, """
            {"Shop":"synthetic-shop","OpKey":"operation-42","InvId":42,"OutSum":42.50,"IncSum":43.00,"State":"HOLD"}
            """);

        var notice = RobokassaResultUrl2Validator.Validate(token, certificate, Shop);

        Assert.Equal("operation-42", notice.OpKey);
        Assert.Equal(42L, notice.InvoiceId);
        Assert.Equal(42.50m, notice.OutSum);
        Assert.Equal(43m, notice.IncSum);
        Assert.Equal("HOLD", notice.State);
    }

    /// <summary>
    /// Пользовательский обработчик получает текст только после проверки подписи, а строгий разбор требует магазин.
    /// </summary>
    [Fact]
    public void VerifiesPayloadForCustomParsingWithoutRelaxingShopValidation()
    {
        const string payload = """{"invoiceId":42,"op_key":"operation-42","Amount":"42.50","Shp_payment":"test-order"}""";
        using var key = RSA.Create(2048);
        using var certificate = CreateCertificate(key);
        var token = Sign(key, payload);
        var segments = token.Split('.');
        segments[1] = Encode(payload.Replace("operation-42", "operation-43", StringComparison.Ordinal));

        Assert.Equal(payload, RobokassaResultUrl2Validator.VerifySignature(token, certificate));
        Assert.Throws<InvalidSignatureException>(() =>
            RobokassaResultUrl2Validator.VerifySignature(string.Join('.', segments), certificate));
        Assert.Throws<InvalidCallbackRequest>(() => RobokassaResultUrl2Validator.Validate(token, certificate, Shop));
    }

    /// <summary>
    /// Изменённый payload и подпись сторонним ключом отклоняются.
    /// </summary>
    [Fact]
    public void RejectsModifiedPayloadAndWrongCertificate()
    {
        using var key = RSA.Create(2048);
        using var certificate = CreateCertificate(key);
        using var otherKey = RSA.Create(2048);
        using var otherCertificate = CreateCertificate(otherKey);
        var valid = Sign(key, Payload);
        var segments = valid.Split('.');
        segments[1] = Encode(Payload.Replace("operation-42", "operation-43", StringComparison.Ordinal));

        Assert.Throws<InvalidSignatureException>(() =>
            RobokassaResultUrl2Validator.Validate(string.Join('.', segments), certificate, Shop));
        Assert.Throws<InvalidSignatureException>(() =>
            RobokassaResultUrl2Validator.Validate(valid, otherCertificate, Shop));
        segments = valid.Split('.');
        segments[2] = "AQ";
        Assert.Throws<InvalidSignatureException>(() =>
            RobokassaResultUrl2Validator.Validate(string.Join('.', segments), certificate, Shop));
    }

    /// <summary>
    /// Неподдерживаемые алгоритмы и критические параметры JWS отклоняются.
    /// </summary>
    [Theory]
    [InlineData("{\"alg\":\"none\"}")]
    [InlineData("{\"alg\":\"HS256\"}")]
    [InlineData("{\"alg\":\"RS256\",\"crit\":[\"custom\"],\"custom\":true}")]
    [InlineData("{\"alg\":\"RS256\",\"b64\":false}")]
    [InlineData("{\"alg\":\"RS256\",\"alg\":\"RS256\"}")]
    public void RejectsUnsupportedOrAmbiguousHeader(string header)
    {
        using var key = RSA.Create(2048);
        using var certificate = CreateCertificate(key);
        var token = Sign(key, Payload, header: header);
        Assert.Throws<InvalidCallbackRequest>(() =>
            RobokassaResultUrl2Validator.Validate(token, certificate, Shop));
    }

    /// <summary>
    /// OpKey возвращается только для однозначно заданной операции нужного магазина.
    /// </summary>
    [Theory]
    [InlineData("{\"data\":{\"shop\":\"another-shop\",\"invId\":42,\"opKey\":\"operation\"}}")]
    [InlineData("{\"data\":{\"shop\":\"synthetic-shop\",\"invId\":42}}")]
    [InlineData("{\"data\":{\"shop\":\"synthetic-shop\",\"invId\":0,\"opKey\":\"operation\"}}")]
    [InlineData("{\"data\":{\"shop\":\"synthetic-shop\",\"invId\":42,\"opKey\":\"operation\",\"OpKey\":\"other\"}}")]
    [InlineData("{\"shop\":\"synthetic-shop\",\"invId\":42,\"opKey\":\"operation\",\"data\":{}}")]
    public void RejectsInvalidOperationPayload(string json)
    {
        using var key = RSA.Create(2048);
        using var certificate = CreateCertificate(key);
        var token = Sign(key, json);
        Assert.Throws<InvalidCallbackRequest>(() =>
            RobokassaResultUrl2Validator.Validate(token, certificate, Shop));
    }

    /// <summary>
    /// Повреждённое тело запроса отклоняется как некорректное уведомление.
    /// </summary>
    [Theory]
    [InlineData("not-a-jws")]
    [InlineData("ab@.e30.invalid")]
    [InlineData("eyJhbGciOiJSUzI1NiJ9.e30.")]
    public void RejectsMalformedToken(string token)
    {
        using var key = RSA.Create(2048);
        using var certificate = CreateCertificate(key);
        Assert.Throws<InvalidCallbackRequest>(() =>
            RobokassaResultUrl2Validator.Validate(token, certificate, Shop));
    }

    /// <summary>
    /// Адрес ResultUrl2 передаётся при старте оплаты и участвует в подписи после чека.
    /// </summary>
    [Fact]
    public void SignsConfiguredResultUrl2InGetAndPost()
    {
        const string callback = "https://shop.example/robokassa/result2?kind=payment&version=1";
        const string encodedCallback = "https%3A%2F%2Fshop.example%2Frobokassa%2Fresult2%3Fkind%3Dpayment%26version%3D1";
        var options = new RobokassaOptions(Shop, "payment-test-password", "result-test-password")
        {
            ResultUrl2 = new Uri(callback)
        };
        using var services = new ServiceCollection().AddRobokassa(options, isTestEnv: true).BuildServiceProvider();
        var forms = services.GetRequiredService<IRobokassaPaymentFormService>();
        var links = services.GetRequiredService<IRobokassaService>();
        var receipt = new RobokassaReceiptRequest(SnoType.Osn,
            [ReceiptOrderItem.FromCost("Позиция", 1, 42.50m, Tax.None)]);

        var form = forms.GeneratePaymentForm(42.50m, 17, receipt).Fields.ToDictionary();
        var link = links.GenerateAuthLink(42.50m, 17, receipt);
        var query = QueryHelpers.ParseQuery(new Uri(link.Link).Query);
        var input = $"{Shop}:42.50:17:{form["Receipt"]}:{encodedCallback}:payment-test-password";
        var expected = Convert.ToHexStringLower(MD5.HashData(Encoding.UTF8.GetBytes(input)));

        Assert.Equal(callback, form["ResultUrl2"]);
        Assert.Equal(callback, query["ResultUrl2"].ToString());
        Assert.Contains("ResultUrl2=" + encodedCallback, link.Link);
        Assert.Equal(expected, form["SignatureValue"]);
        Assert.Equal(expected, query["SignatureValue"].ToString());
    }

    private static X509Certificate2 CreateCertificate(RSA key)
    {
        var now = DateTimeOffset.UtcNow;
        return new CertificateRequest("CN=ResultUrl2 Test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(now.AddDays(-1), now.AddDays(1));
    }

    private static string Sign(RSA key, string json, string algorithm = "RS256", string? header = null)
    {
        var input = Encode(header ?? $$"""{"alg":"{{algorithm}}","typ":"JWT"}""") + "." + Encode(json);
        var hash = algorithm switch
        {
            "RS256" => HashAlgorithmName.SHA256,
            "RS384" => HashAlgorithmName.SHA384,
            "RS512" => HashAlgorithmName.SHA512,
            _ => throw new ArgumentOutOfRangeException(nameof(algorithm))
        };
        var signature = key.SignData(Encoding.ASCII.GetBytes(input), hash, RSASignaturePadding.Pkcs1);
        return input + "." + WebEncoders.Base64UrlEncode(signature);
    }

    private static string Encode(string value) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(value));
}
