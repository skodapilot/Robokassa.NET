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
        [JsonProperty("sno")] public string Sno { get; set; }

        [JsonProperty("items")] public IList<ReceiptOrderItem> Items { get; set; }

        /// <summary>
        /// Итог чека по всем позициям.
        /// </summary>
        [JsonIgnore]
        public decimal TotalPrice => Items.Sum(item => item.Sum);

        public RobokassaReceiptRequest(SnoType snoType, IList<ReceiptOrderItem> items)
        {
            Sno = snoType.ToSnakeCaseName();
            Items = items;
        }

        /// <summary>
        /// Возвращает URL-кодированный компактный JSON для поля Receipt и строки подписи.
        /// </summary>
        public override string ToString() => HttpUtility.UrlEncode(JsonConvert.SerializeObject(this, Formatting.None));
    }
}
