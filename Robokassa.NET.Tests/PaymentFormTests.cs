using System.Security.Cryptography;
using System.Text;
using System.Web;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Robokassa.NET.Enums;
using Robokassa.NET.Exceptions;
using Robokassa.NET.Models;
using Xunit;

namespace Robokassa.NET.Tests;

/// <summary>
/// Проверяет совместимость подписей и представление чека в POST-форме.
/// </summary>
public sealed class PaymentFormTests
{
    private const string Shop = "example-shop";
    private const string Password1 = "payment-test-password";
    private const string Password2 = "result-test-password";

    /// <summary>
    /// Существующая регистрация продолжает использовать MD5 для ссылок, форм и уведомлений.
    /// </summary>
    [Fact]
    public void ExistingRegistrationDefaultsToMd5()
    {
        using var services = new ServiceCollection()
            .AddRobokassa(Shop, Password1, Password2, isTestEnv: true)
            .BuildServiceProvider();

        var links = services.GetRequiredService<IRobokassaService>();
        var forms = services.GetRequiredService<IRobokassaPaymentFormService>();
        var validator = services.GetRequiredService<IRobokassaPaymentValidator>();
        var link = links.GenerateAuthLink(42.50m, 17);
        var form = forms.GeneratePaymentForm(42.50m, 17);
        var linkFields = QueryHelpers.ParseQuery(new Uri(link.Link).Query);
        var formFields = form.Fields.ToDictionary();
        var expected = Sign(RobokassaHashAlgorithm.Md5, $"{Shop}:42.50:17:{Password1}");

        Assert.Equal(Shop, linkFields["MrchLogin"].ToString());
        Assert.Equal("1", linkFields["isTest"].ToString());
        Assert.Equal(expected, linkFields["SignatureValue"].ToString());
        Assert.Equal(expected, formFields["SignatureValue"]);
        validator.CheckResult("42.500000", 17, Sign(RobokassaHashAlgorithm.Md5, $"42.500000:17:{Password2}"));
    }

    /// <summary>
    /// Выбранный алгоритм применяется к запуску платежа и callback.
    /// </summary>
    [Theory]
    [InlineData(RobokassaHashAlgorithm.Md5)]
    [InlineData(RobokassaHashAlgorithm.Sha1)]
    [InlineData(RobokassaHashAlgorithm.Sha256)]
    [InlineData(RobokassaHashAlgorithm.Sha384)]
    [InlineData(RobokassaHashAlgorithm.Sha512)]
    public void ConfiguresTheSameAlgorithmForLinkFormAndCallback(RobokassaHashAlgorithm algorithm)
    {
        using var services = new ServiceCollection()
            .AddRobokassa(Shop, Password1, Password2, isTestEnv: true, hashAlgorithm: algorithm)
            .BuildServiceProvider();
        var links = services.GetRequiredService<IRobokassaService>();
        var forms = services.GetRequiredService<IRobokassaPaymentFormService>();
        var validator = services.GetRequiredService<IRobokassaPaymentValidator>();
        var link = links.GenerateAuthLink(42.50m, 17);
        var form = forms.GeneratePaymentForm(42.50m, 17);
        var expected = Sign(algorithm, $"{Shop}:42.50:17:{Password1}");
        var resultInput = $"42.500000:17:{Password2}";

        Assert.Equal(expected, QueryHelpers.ParseQuery(new Uri(link.Link).Query)["SignatureValue"].ToString());
        Assert.Equal(expected, form.Fields.ToDictionary()["SignatureValue"]);
        validator.CheckResult("42.500000", 17, Sign(algorithm, resultInput));

        if (algorithm != RobokassaHashAlgorithm.Md5)
        {
            Assert.Throws<InvalidSignatureException>(() =>
                validator.CheckResult("42.500000", 17, Sign(RobokassaHashAlgorithm.Md5, resultInput)));
        }
    }

    /// <summary>
    /// Подписывается ровно то значение Receipt, которое Robokassa получит после разбора POST-формы.
    /// </summary>
    [Fact]
    public async Task PostsSignedReceiptWithUnitCostAndLineSum()
    {
        var service = new RobokassaService(new RobokassaOptions(Shop, Password1, Password2)
        {
            HashAlgorithm = RobokassaHashAlgorithm.Sha256
        }, isTestEnv: true);
        var receipt = new RobokassaReceiptRequest(SnoType.Osn,
        [
            ReceiptOrderItem.FromCost("Проверка + настройка", quantity: 3, cost: 12.50m, Tax.None),
            new ReceiptOrderItem("Скидка \"Комплект\" & услуги", 2, 20m, Tax.None, null, null)
        ]);
        var shp = new CustomShpParameters();
        shp.Add("user", "Анна + Боб");
        shp.Add("order", "A&42");
        var form = service.GeneratePaymentForm(57.50m, 17, receipt, shp);

        using var content = new FormUrlEncodedContent(form.Fields);
        var body = await content.ReadAsStringAsync();
        var fields = QueryHelpers.ParseQuery("?" + body);
        var encodedReceipt = fields["Receipt"].ToString();
        var json = JObject.Parse(HttpUtility.UrlDecode(encodedReceipt));
        var items = (JArray)json["items"]!;
        var link = service.GenerateAuthLink(57.50m, 17, receipt, shp);
        var query = QueryHelpers.ParseQuery(new Uri(link.Link).Query);
        var signatureInput = $"{Shop}:57.50:17:{encodedReceipt}:{Password1}:" +
            $"Shp_order={fields["Shp_order"]}:Shp_user={fields["Shp_user"]}";

        Assert.Equal("https://auth.robokassa.ru/Merchant/Index.aspx", form.ActionUrl);
        Assert.Equal("application/x-www-form-urlencoded", content.Headers.ContentType?.MediaType);
        Assert.Contains("Receipt=%25", body);
        Assert.Equal(Shop, fields["MerchantLogin"].ToString());
        Assert.Equal("1", fields["IsTest"].ToString());
        Assert.Equal("57.50", fields["OutSum"].ToString());
        Assert.Equal("A&42", HttpUtility.UrlDecode(fields["Shp_order"].ToString()));
        Assert.Equal("Анна + Боб", HttpUtility.UrlDecode(fields["Shp_user"].ToString()));
        Assert.Equal(Sign(RobokassaHashAlgorithm.Sha256, signatureInput), fields["SignatureValue"].ToString());
        Assert.Equal(encodedReceipt, query["Receipt"].ToString());
        Assert.Equal(fields["SignatureValue"].ToString(), query["SignatureValue"].ToString());
        Assert.Equal(57.50m, receipt.TotalPrice);
        Assert.Null(json["TotalPrice"]);
        Assert.Equal("Проверка + настройка", (string?)items[0]["name"]);
        Assert.Equal(12.50m, (decimal?)items[0]["cost"]);
        Assert.Null(items[0]["sum"]);
        Assert.Equal("Скидка \"Комплект\" & услуги", (string?)items[1]["name"]);
        Assert.Equal(20m, (decimal?)items[1]["sum"]);
        Assert.Null(items[1]["cost"]);
    }

    /// <summary>
    /// Модель сохраняет переданный способ указания цены при чтении JSON.
    /// </summary>
    [Theory]
    [InlineData("{\"name\":\"Товар\",\"quantity\":2,\"cost\":7.5,\"tax\":\"none\"}", true, false)]
    [InlineData("{\"name\":\"Товар\",\"quantity\":2,\"sum\":15,\"tax\":\"none\"}", false, true)]
    [InlineData("{\"name\":\"Товар\",\"quantity\":2,\"cost\":7.5,\"sum\":15,\"tax\":\"none\"}", true, true)]
    public void ReceiptItemRoundTripsPriceFields(string json, bool hasCost, bool hasSum)
    {
        var item = JsonConvert.DeserializeObject<ReceiptOrderItem>(json)!;
        var serialized = JObject.FromObject(item);

        Assert.Equal(15m, item.Sum);
        Assert.Equal(hasCost, serialized["cost"] != null);
        Assert.Equal(hasSum, serialized["sum"] != null);
    }

    /// <summary>
    /// Итог с учётом скидки может сопровождать цену за единицу.
    /// </summary>
    [Fact]
    public void IncludesBothPriceFieldsWhenProvided()
    {
        var item = ReceiptOrderItem.FromCost("Товар", 3, 10m, Tax.None, sum: 27m);
        var json = JObject.FromObject(item);

        Assert.Equal(10m, (decimal?)json["cost"]);
        Assert.Equal(27m, (decimal?)json["sum"]);
        Assert.Equal(27m, item.Sum);
    }

    /// <summary>
    /// Форма не формируется при несовпадении суммы чека с оплатой.
    /// </summary>
    [Fact]
    public void RejectsMismatchedReceiptTotal()
    {
        var service = new RobokassaService(new RobokassaOptions(Shop, Password1, Password2), isTestEnv: true);
        var receipt = new RobokassaReceiptRequest(SnoType.Osn,
            [ReceiptOrderItem.FromCost("Товар", 2, 10m, Tax.None)]);

        Assert.Throws<ArgumentException>(() => service.GeneratePaymentForm(10m, 17, receipt));
    }

    /// <summary>
    /// Ссылка и POST-форма подписывают адреса и методы переадресации в порядке Robokassa.
    /// </summary>
    [Fact]
    public void SignsRedirectsAndLongInvoiceForLinkAndForm()
    {
        const long invoice = 3000000042;
        var options = new RobokassaOptions(Shop, Password1, Password2)
        {
            PaymentEndpoint = new Uri("https://gateway.test/pay?locale=ru"),
            ResultUrl2 = new Uri("https://shop.test/notify"),
            SuccessUrl2 = new Uri("https://shop.test/success?from=pay&version=2"),
            SuccessUrl2Method = "post",
            FailUrl2 = new Uri("https://shop.test/fail")
        };
        var service = new RobokassaService(options, isTestEnv: false);
        var receipt = new RobokassaReceiptRequest([ReceiptOrderItem.FromCost("Позиция", 1, 42.50m, Tax.None)]);
        var form = service.GeneratePaymentForm(42.50m, invoice, receipt);
        var fields = form.Fields.ToDictionary();
        var link = service.GenerateAuthLink(42.50m, invoice, receipt);
        var query = QueryHelpers.ParseQuery(new Uri(link.Link).Query);
        var input = $"{Shop}:42.50:3000000042:{fields["Receipt"]}:" +
            "https%3A%2F%2Fshop.test%2Fnotify:https%3A%2F%2Fshop.test%2Fsuccess%3Ffrom%3Dpay%26version%3D2:POST:" +
            $"https%3A%2F%2Fshop.test%2Ffail:GET:{Password1}";

        Assert.Equal(options.PaymentEndpoint.AbsoluteUri, form.ActionUrl);
        Assert.Equal("ru", query["locale"].ToString());
        Assert.Equal("3000000042", fields["InvId"]);
        Assert.Equal("3000000042", query["InvId"].ToString());
        Assert.Equal(options.SuccessUrl2.AbsoluteUri, fields["SuccessUrl2"]);
        Assert.Equal(fields["SuccessUrl2"], query["SuccessUrl2"].ToString());
        Assert.Equal("POST", fields["SuccessUrl2Method"]);
        Assert.Equal("GET", fields["FailUrl2Method"]);
        Assert.Null(JObject.Parse(HttpUtility.UrlDecode(fields["Receipt"]))["sno"]);
        Assert.Equal(Sign(RobokassaHashAlgorithm.Md5, input), fields["SignatureValue"]);
        Assert.Equal(fields["SignatureValue"], query["SignatureValue"].ToString());

        options.FailUrl2Method = "PATCH";
        Assert.Throws<InvalidOperationException>(() => service.GeneratePaymentForm(42.50m, invoice, receipt));
    }

    /// <summary>
    /// При собственной сборке формы подписываются переданные значения и сохраняется порядок модификаторов.
    /// </summary>
    [Fact]
    public void SignsSuppliedModifiersAndShpInProtocolOrder()
    {
        var modifiers = new Dictionary<string, string>
        {
            ["Token"] = "test-token",
            ["FailUrl2Method"] = "GET",
            ["SuccessUrl2"] = "https://shop.test/success",
            ["Receipt"] = "%7B%7D",
            ["StepByStep"] = "true"
        };
        KeyValuePair<string, string>[] shp = [new("Shp_z", "a & b"), new("Shp_a", "first")];
        var expected = Sign(RobokassaHashAlgorithm.Sha256,
            $"{Shop}:42.505::%7B%7D:true:https://shop.test/success:GET:test-token:{Password1}:Shp_a=first:Shp_z=a & b");

        var actual = RobokassaPaymentSignature.CreateStartSignature(
            Shop, "42.505", null!, Password1, RobokassaHashAlgorithm.Sha256, modifiers, shp);

        Assert.Equal(expected, actual);
    }

    /// <summary>
    /// При проверке подписи сохраняются ведущие нули и разрядность номера счёта.
    /// </summary>
    [Theory]
    [InlineData("3000000042")]
    [InlineData("0003000000042")]
    public void CallbackUsesRawInvoiceAndThePasswordForTheEndpoint(string invoice)
    {
        const string sum = "42.500000";
        var options = new RobokassaOptions(Shop, Password1, Password2) { HashAlgorithm = RobokassaHashAlgorithm.Sha256 };
        using var services = new ServiceCollection().AddRobokassa(options, isTestEnv: true).BuildServiceProvider();
        var validator = services.GetRequiredService<RobokassaCallbackValidator>();
        KeyValuePair<string, string>[] shp = [new("Shp_z", "a & b"), new("Shp_a", "first")];
        var result = Sign(options.HashAlgorithm, $"{sum}:{invoice}:{Password2}:Shp_a=first:Shp_z=a & b");
        var success = Sign(options.HashAlgorithm, $"{sum}:{invoice}:{Password1}:Shp_a=first:Shp_z=a & b");

        validator.CheckResult(sum, invoice, result, shp);
        RobokassaCallbackValidator.CheckSuccess(options, sum, invoice, success, shp);
        Assert.Throws<InvalidSignatureException>(() => validator.CheckResult(sum, invoice, success, shp));
        Assert.Throws<InvalidSignatureException>(() => RobokassaCallbackValidator.CheckSuccess(options, sum, invoice, result, shp));
        Assert.Throws<InvalidSignatureException>(() => validator.CheckResult("43.00", invoice, result, shp));
    }

    private static string Sign(RobokassaHashAlgorithm algorithm, string input)
    {
        var bytes = Encoding.UTF8.GetBytes(input);
        var hash = algorithm switch
        {
            RobokassaHashAlgorithm.Md5 => MD5.HashData(bytes),
            RobokassaHashAlgorithm.Sha1 => SHA1.HashData(bytes),
            RobokassaHashAlgorithm.Sha256 => SHA256.HashData(bytes),
            RobokassaHashAlgorithm.Sha384 => SHA384.HashData(bytes),
            RobokassaHashAlgorithm.Sha512 => SHA512.HashData(bytes),
            _ => throw new ArgumentOutOfRangeException(nameof(algorithm))
        };
        return Convert.ToHexStringLower(hash);
    }
}
