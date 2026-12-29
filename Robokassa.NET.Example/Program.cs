using System.Net;
using Robokassa.NET;
using Robokassa.NET.Enums;
using Robokassa.NET.Example;
using Robokassa.NET.Models;

const int invoiceId = 123;
var receipt = new RobokassaReceiptRequest(SnoType.Patent,
[
    new ReceiptOrderItem("Аквадискотека", 1, 700m, Tax.Vat110, PaymentMethod.FullPayment, PaymentObject.Payment),
    ReceiptOrderItem.FromCost("Сопровождение", quantity: 2, cost: 150m, Tax.Vat110,
        PaymentMethod.FullPayment, PaymentObject.Service)
]);

var builder = WebApplication.CreateBuilder(args);
var options = builder.Configuration.GetSection("RobokassaOptions");
var shopName = options["ShopName"];
var password1 = options["Password1"];
var password2 = options["Password2"];
var hashAlgorithm = options.GetValue("HashAlgorithm", RobokassaHashAlgorithm.Md5);

if (string.IsNullOrWhiteSpace(shopName) || string.IsNullOrWhiteSpace(password1) || string.IsNullOrWhiteSpace(password2))
    throw new InvalidOperationException("Set RobokassaOptions:ShopName, Password1 and Password2 to run the example.");

builder.Services.AddControllers();
builder.Services.AddRobokassa(shopName, password1, password2, isTestEnv: true, hashAlgorithm: hashAlgorithm);
builder.Services.AddSingleton(services =>
    new PaymentProcessor(invoiceId, receipt.TotalPrice, services.GetRequiredService<ILogger<PaymentProcessor>>()));

var app = builder.Build();
app.UseHttpsRedirection();
app.MapControllers();

app.MapGet("/", (IRobokassaPaymentFormService payments) =>
{
    var form = payments.GeneratePaymentForm(receipt.TotalPrice, invoiceId, receipt);
    var fields = string.Join(Environment.NewLine, form.Fields.Select(field =>
        $"<input type=\"hidden\" name=\"{WebUtility.HtmlEncode(field.Key)}\" value=\"{WebUtility.HtmlEncode(field.Value)}\">"));

    return Results.Content($$"""
        <!doctype html>
        <html lang="ru">
        <head><meta charset="utf-8"><title>Тестовая оплата Robokassa</title></head>
        <body>
            <form method="post" action="{{WebUtility.HtmlEncode(form.ActionUrl)}}">
                {{fields}}
                <button type="submit">Оплатить тестовый заказ</button>
            </form>
        </body>
        </html>
        """, "text/html; charset=utf-8");
});

app.Run();

/// <summary>
/// Точка входа примера ASP.NET Core.
/// </summary>
public partial class Program
{
}
