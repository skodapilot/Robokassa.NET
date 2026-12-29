namespace Robokassa.NET.Models
{
    /// <summary>
    /// Проверенное уведомление ResultUrl2 для сопоставления с заказом магазина.
    /// </summary>
    public sealed class RobokassaResultUrl2Notification
    {
        /// <summary>Идентификатор магазина из подписанного уведомления.</summary>
        public string Shop { get; }

        /// <summary>Номер счёта магазина.</summary>
        public long InvoiceId { get; }

        /// <summary>Идентификатор операции Robokassa, используемый в запросах возврата.</summary>
        public string OpKey { get; }

        /// <summary>Состояние операции, если оно передано в уведомлении.</summary>
        public string State { get; }

        /// <summary>Способ оплаты, если он передан в уведомлении.</summary>
        public string PaymentMethod { get; }

        /// <summary>Значение OutSum, если оно передано в уведомлении.</summary>
        public decimal? OutSum { get; }

        /// <summary>Значение IncSum, если оно передано в уведомлении.</summary>
        public decimal? IncSum { get; }

        /// <summary>
        /// Создаёт результат проверки уведомления магазина.
        /// </summary>
        internal RobokassaResultUrl2Notification(string shop, long invoiceId, string opKey, string state,
            string paymentMethod, decimal? outSum, decimal? incSum)
        {
            Shop = shop;
            InvoiceId = invoiceId;
            OpKey = opKey;
            State = state;
            PaymentMethod = paymentMethod;
            OutSum = outSum;
            IncSum = incSum;
        }
    }
}
