using Robokassa.NET.Models;

namespace Robokassa.NET
{
    /// <summary>
    /// Формирует данные для перехода на оплату методом POST.
    /// </summary>
    public interface IRobokassaPaymentFormService
    {
        /// <summary>
        /// Возвращает адрес и подписанные поля POST-формы, включая чек, если он передан.
        /// </summary>
        PaymentForm GeneratePaymentForm(decimal totalAmount, int invoiceId,
            RobokassaReceiptRequest receipt = null, CustomShpParameters shpParameters = null);
    }
}
