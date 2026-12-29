using System;
using Newtonsoft.Json;
using Robokassa.NET.Enums;
using Robokassa.NET.Extensions;

namespace Robokassa.NET.Models
{
    /// <summary>
    /// Позиция фискального чека с итоговой суммой или ценой за единицу.
    /// </summary>
    public class ReceiptOrderItem
    {
        [JsonProperty("name")] public string Name { get; }

        [JsonProperty("quantity")] public int Quantity { get; }

        /// <summary>
        /// Итог позиции для расчёта суммы чека.
        /// </summary>
        [JsonIgnore]
        public decimal Sum { get; }

        /// <summary>
        /// Цена единицы товара, если она указана.
        /// </summary>
        [JsonProperty("cost", NullValueHandling = NullValueHandling.Ignore)]
        public decimal? Cost { get; }

        [JsonProperty("sum", NullValueHandling = NullValueHandling.Ignore)]
        private decimal? SerializedSum { get; }

        [JsonProperty("nomenclatureCode")] public string NomenclatureCode { get; }

        [JsonProperty("payment_method")] public string PaymentMethod { get; }

        [JsonProperty("payment_object")] public string PaymentObject { get; }

        [JsonProperty("tax")] public string Tax { get; }

        /// <summary>
        /// Создаёт позицию с итоговой суммой за всё количество товара.
        /// </summary>
        /// <param name="name">Наименование товара или услуги.</param>
        /// <param name="quantity">Количество единиц товара.</param>
        /// <param name="sum">Полная сумма позиции в рублях с учётом скидок.</param>
        /// <param name="tax">Налоговая ставка.</param>
        /// <param name="paymentMethod">Признак способа расчёта.</param>
        /// <param name="paymentObject">Признак предмета расчёта.</param>
        /// <param name="nomenclatureCode">Маркировка товара.</param>
        public ReceiptOrderItem(string name, int quantity, decimal sum, Tax tax, PaymentMethod? paymentMethod,
            PaymentObject? paymentObject, string nomenclatureCode = null)
            : this(name, quantity, null, sum, tax.ToSnakeCaseName(), paymentMethod?.ToSnakeCaseName(),
                paymentObject?.ToSnakeCaseName(), nomenclatureCode)
        {
        }

        /// <summary>
        /// Создаёт позицию с ценой единицы и необязательной итоговой суммой с учётом скидок.
        /// </summary>
        public static ReceiptOrderItem FromCost(string name, int quantity, decimal cost, Tax tax,
            PaymentMethod? paymentMethod = null, PaymentObject? paymentObject = null, string nomenclatureCode = null,
            decimal? sum = null) =>
            new ReceiptOrderItem(name, quantity, cost, sum, tax.ToSnakeCaseName(), paymentMethod?.ToSnakeCaseName(),
                paymentObject?.ToSnakeCaseName(), nomenclatureCode);

        [JsonConstructor]
        private ReceiptOrderItem(string name, int quantity, decimal? cost, decimal? sum, string tax,
            string paymentMethod, string paymentObject, string nomenclatureCode)
        {
            if (!sum.HasValue && !cost.HasValue)
                throw new ArgumentException("A receipt item must specify a sum or unit cost.", nameof(sum));

            Name = name ?? throw new ArgumentNullException(nameof(name));
            Quantity = quantity;
            Cost = cost;
            Sum = sum ?? cost.Value * quantity;
            SerializedSum = sum;
            NomenclatureCode = nomenclatureCode;
            PaymentMethod = paymentMethod;
            PaymentObject = paymentObject;
            Tax = tax;
        }
    }
}
