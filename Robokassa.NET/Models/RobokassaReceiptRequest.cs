using System.Collections.Generic;
using System.Linq;
using System.Web;
using Newtonsoft.Json;
using Robokassa.NET.Enums;
using Robokassa.NET.Extensions;

namespace Robokassa.NET.Models
{
    /// <summary>
    /// Фискальный чек, передаваемый при запуске оплаты.
    /// </summary>
    public class RobokassaReceiptRequest
    {
        /// <summary>
        /// Система налогообложения. Если не задана, поле не отправляется.
        /// </summary>
        [JsonProperty("sno", NullValueHandling = NullValueHandling.Ignore)] public string Sno { get; set; }

        [JsonProperty("items")] public IList<ReceiptOrderItem> Items { get; set; }

        /// <summary>
        /// Итог чека по всем позициям.
        /// </summary>
        [JsonIgnore]
        public decimal TotalPrice => Items.Sum(item => item.Sum);

        /// <summary>
        /// Создаёт чек с указанной системой налогообложения.
        /// </summary>
        public RobokassaReceiptRequest(SnoType snoType, IList<ReceiptOrderItem> items) : this(items)
        {
            Sno = snoType.ToSnakeCaseName();
        }

        /// <summary>
        /// Создаёт чек без явного указания системы налогообложения.
        /// </summary>
        [JsonConstructor]
        public RobokassaReceiptRequest(IList<ReceiptOrderItem> items)
        {
            Items = items;
        }

        /// <summary>
        /// Возвращает URL-кодированный компактный JSON для поля Receipt и строки подписи.
        /// </summary>
        public override string ToString() => HttpUtility.UrlEncode(JsonConvert.SerializeObject(this, Formatting.None));
    }
}
