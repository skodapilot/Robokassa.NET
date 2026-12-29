using Robokassa.NET;
using Robokassa.NET.Enums;
using Robokassa.NET.Example;
using Robokassa.NET.Models;

const int invoiceId = 123;
var receipt = new RobokassaReceiptRequest(SnoType.Patent,
[
    new ReceiptOrderItem("Аквадискотека", 1, 1_000m, Tax.Vat110, PaymentMethod.FullPayment, PaymentObject.Payment)
]);

var builder = WebApplication.CreateBuilder(args);
var options = builder.Configuration.GetSection("RobokassaOptions");
var shopName = options["ShopName"];
var password1 = options["Password1"];
var password2 = options["Password2"];

if (string.IsNullOrWhiteSpace(shopName) || string.IsNullOrWhiteSpace(password1) || string.IsNullOrWhiteSpace(password2))
    throw new InvalidOperationException("Set RobokassaOptions:ShopName, Password1 and Password2 to run the example.");

builder.Services.AddControllers();
builder.Services.AddRobokassa(shopName, password1, password2, isTestEnv: true);
builder.Services.AddSingleton(services =>
    new PaymentProcessor(invoiceId, receipt.TotalPrice, services.GetRequiredService<ILogger<PaymentProcessor>>()));

var app = builder.Build();
app.UseHttpsRedirection();
app.MapControllers();

var robokassa = app.Services.GetRequiredService<IRobokassaService>();
var paymentUrl = robokassa.GenerateAuthLink(receipt.TotalPrice, invoiceId, receipt, shpParameters: null);
Console.WriteLine(paymentUrl.Link);

app.Run();

/// <summary>
/// Точка входа примера ASP.NET Core.
/// </summary>
public partial class Program
{
}
