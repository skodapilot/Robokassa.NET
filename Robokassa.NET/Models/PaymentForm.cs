using System.Collections.Generic;

namespace Robokassa.NET.Models
{
    /// <summary>
    /// Платёжная форма Robokassa для отправки методом POST.
    /// </summary>
    public sealed class PaymentForm
    {
        /// <summary>
        /// Адрес, на который отправляется форма.
        /// </summary>
        public string ActionUrl { get; }

        /// <summary>
        /// Значения HTML-полей формы. Браузер кодирует их при отправке запроса.
        /// </summary>
        public IReadOnlyList<KeyValuePair<string, string>> Fields { get; }

        /// <summary>
        /// Создаёт форму из подписанных полей запроса оплаты.
        /// </summary>
        internal PaymentForm(string actionUrl, List<KeyValuePair<string, string>> fields)
        {
            ActionUrl = actionUrl;
            Fields = fields.AsReadOnly();
        }
    }
}
