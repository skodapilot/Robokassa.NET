using Microsoft.AspNetCore.Mvc;

namespace Robokassa.NET.Example.Controllers;

/// <summary>
/// Показывает покупателю состояние оплаты при возврате с платёжной страницы.
/// </summary>
[Route("shop/paymentResult")]
public sealed class ResultPaymentViewController(PaymentProcessor paymentProcessor) : ControllerBase
{
    /// <summary>
    /// Показывает, получено ли серверное подтверждение оплаты.
    /// </summary>
    [HttpGet("success")]
    public IActionResult Success(int invId) =>
        Ok(paymentProcessor.IsPaid(invId) ? "Оплата подтверждена." : "Ожидаем подтверждение оплаты.");

    /// <summary>
    /// Показывает сообщение при возврате со страницы неуспешной оплаты.
    /// </summary>
    [HttpGet("fail")]
    public IActionResult Fail() => Ok("Оплата не завершена.");
}
