using System;
using System.Collections.Generic;

namespace Robokassa.NET.Models
{
    /// <summary>
    /// Параметры запроса возврата Robokassa.
    /// </summary>
    public sealed class RobokassaRefundRequest
    {
        /// <summary>Идентификатор оплаченной операции Robokassa.</summary>
        public string OpKey { get; }

        /// <summary>Сумма частичного возврата. Для полного возврата значение не задано.</summary>
        public decimal? RefundSum { get; }

        /// <summary>Позиции фискального чека возврата, если нужен чек.</summary>
        public IReadOnlyList<RobokassaRefundInvoiceItem> InvoiceItems { get; }

        /// <summary>
        /// Создаёт запрос на полный или частичный возврат.
        /// </summary>
        public RobokassaRefundRequest(string opKey, decimal? refundSum = null,
            IReadOnlyList<RobokassaRefundInvoiceItem> invoiceItems = null)
        {
            if (string.IsNullOrWhiteSpace(opKey))
                throw new ArgumentException("Robokassa operation key is required.", nameof(opKey));

            if (refundSum.HasValue && refundSum.Value <= 0)
                throw new ArgumentOutOfRangeException(nameof(refundSum), "Partial refund amount must be positive.");

            if (invoiceItems != null)
            {
                var lines = new List<RobokassaRefundInvoiceItem>(invoiceItems);
                if (lines.Count == 0 || lines.Contains(null))
                    throw new ArgumentException("A refund receipt must contain valid items.", nameof(invoiceItems));

                InvoiceItems = lines.AsReadOnly();
            }

            OpKey = opKey;
            RefundSum = refundSum;
        }
    }
}
