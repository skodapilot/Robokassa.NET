using System;

namespace Robokassa.NET.Models
{
    /// <summary>
    /// Позиция фискального чека возврата.
    /// </summary>
    public sealed class RobokassaRefundInvoiceItem
    {
        /// <summary>Наименование товара или услуги.</summary>
        public string Name { get; }

        /// <summary>Количество.</summary>
        public decimal Quantity { get; }

        /// <summary>Цена единицы.</summary>
        public decimal Cost { get; }

        /// <summary>Код налоговой ставки Robokassa.</summary>
        public string Tax { get; }

        /// <summary>Код способа расчёта Robokassa.</summary>
        public string PaymentMethod { get; }

        /// <summary>Код предмета расчёта Robokassa.</summary>
        public string PaymentObject { get; }

        /// <summary>
        /// Создаёт позицию с данными, передаваемыми в InvoiceItems.
        /// </summary>
        public RobokassaRefundInvoiceItem(string name, decimal quantity, decimal cost, string tax,
            string paymentMethod = null, string paymentObject = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Refund item name is required.", nameof(name));
            if (string.IsNullOrWhiteSpace(tax))
                throw new ArgumentException("Refund item tax is required.", nameof(tax));

            Name = name;
            Quantity = quantity;
            Cost = cost;
            Tax = tax;
            PaymentMethod = paymentMethod;
            PaymentObject = paymentObject;
        }
    }
}
