using System;

namespace Robokassa.NET.Models
{
    /// <summary>
    /// Состояние заявки на возврат, возвращённое Robokassa.
    /// </summary>
    public sealed class RobokassaRefundStatus
    {
        /// <summary>Идентификатор заявки на возврат.</summary>
        public Guid RequestId { get; }

        /// <summary>Сумма возврата.</summary>
        public decimal Amount { get; }

        /// <summary>Код состояния Robokassa, например processing, finished или canceled.</summary>
        public string Label { get; }

        /// <summary>
        /// Создаёт состояние заявки из ответа Robokassa.
        /// </summary>
        internal RobokassaRefundStatus(Guid requestId, decimal amount, string label)
        {
            RequestId = requestId;
            Amount = amount;
            Label = label;
        }
    }
}
