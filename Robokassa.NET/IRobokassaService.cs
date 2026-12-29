using Robokassa.NET.Models;

namespace Robokassa.NET
{
    /// <summary>
    /// Формирует ссылки для перехода на платёжную страницу Robokassa.
    /// </summary>
    public interface IRobokassaService
    {
        /// <summary>
        /// Возвращает платёжную ссылку с подписанными параметрами.
        /// </summary>
        PaymentUrl GenerateAuthLink(decimal totalAmount, int invoiceId,
            RobokassaReceiptRequest receipt = null, CustomShpParameters shpParameters = null);
    }
}
