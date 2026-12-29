using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Robokassa.NET.Exceptions;

namespace Robokassa.NET.Example.Controllers;

/// <summary>
/// Принимает серверные уведомления Robokassa на ResultURL.
/// </summary>
[Route("paymentResult")]
public sealed class RobokassaTestController(
    IRobokassaPaymentValidator validator,
    PaymentProcessor paymentProcessor) : ControllerBase
{
    /// <summary>
    /// Возвращает подтверждение после проверки подписи и оплаты заказа.
    /// </summary>
    [HttpPost]
    [Consumes("application/x-www-form-urlencoded")]
    public async Task<IActionResult> Process(CancellationToken cancellationToken)
    {
        var form = await Request.ReadFormAsync(cancellationToken);
        var outSum = form["OutSum"];
        var invoice = form["InvId"];
        var signature = form["SignatureValue"];

        if (outSum.Count != 1 || invoice.Count != 1 || signature.Count != 1 ||
            !int.TryParse(invoice[0], NumberStyles.None, CultureInfo.InvariantCulture, out var invoiceId) ||
            invoiceId <= 0)
        {
            return BadRequest();
        }

        var shpParameters = new List<KeyValuePair<string, string>>();
        foreach (var parameter in form)
        {
            if (!parameter.Key.StartsWith("Shp_", StringComparison.Ordinal))
                continue;

            if (parameter.Value.Count != 1)
                return BadRequest();

            shpParameters.Add(new KeyValuePair<string, string>(parameter.Key, parameter.Value.ToString()));
        }

        var amountText = outSum.ToString();
        try
        {
            validator.CheckResult(amountText, invoiceId, signature.ToString(), shpParameters.ToArray());
        }
        catch (RobokassaBaseException)
        {
            return BadRequest();
        }

        if (!decimal.TryParse(amountText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) ||
            !paymentProcessor.TryAcceptPayment(invoiceId, amount))
        {
            return BadRequest();
        }

        return Content($"OK{invoiceId.ToString(CultureInfo.InvariantCulture)}", "text/plain");
    }
}
