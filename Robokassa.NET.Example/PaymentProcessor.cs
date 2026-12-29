namespace Robokassa.NET.Example;

/// <summary>
/// Хранит состояние одного демонстрационного заказа в памяти процесса.
/// </summary>
public sealed class PaymentProcessor(int invoiceId, decimal expectedAmount, ILogger<PaymentProcessor> logger)
{
    private int _paid;

    /// <summary>
    /// Принимает оплату известного заказа на ожидаемую сумму и отмечает её ровно один раз.
    /// </summary>
    public bool TryAcceptPayment(int receivedInvoiceId, decimal receivedAmount)
    {
        if (receivedInvoiceId != invoiceId || receivedAmount != expectedAmount)
            return false;

        if (Interlocked.Exchange(ref _paid, 1) == 0)
            logger.LogInformation("Payment accepted for invoice {InvoiceId}.", invoiceId);

        return true;
    }

    /// <summary>
    /// Возвращает состояние оплаты указанного заказа.
    /// </summary>
    public bool IsPaid(int receivedInvoiceId) => receivedInvoiceId == invoiceId && Volatile.Read(ref _paid) == 1;
}
