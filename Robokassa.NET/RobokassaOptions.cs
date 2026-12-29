using System;
using Robokassa.NET.Enums;

namespace Robokassa.NET
{
    /// <summary>
    /// Настройки магазина Robokassa.
    /// </summary>
    public class RobokassaOptions
    {
        public string ShopName { get; set; }
        public string Password1 { get; set; }
        public string Password2 { get; set; }

        /// <summary>
        /// Алгоритм подписи, совпадающий с техническими настройками магазина.
        /// </summary>
        public RobokassaHashAlgorithm HashAlgorithm { get; set; } = RobokassaHashAlgorithm.Md5;

        /// <summary>
        /// Адрес дополнительного уведомления, передаваемый при запуске оплаты.
        /// </summary>
        public Uri ResultUrl2 { get; set; }

        /// <summary>
        /// Адрес платёжной формы.
        /// </summary>
        public Uri PaymentEndpoint { get; set; } = new Uri("https://auth.robokassa.ru/Merchant/Index.aspx");

        /// <summary>
        /// Адрес переадресации при успешной оплате.
        /// </summary>
        public Uri SuccessUrl2 { get; set; }

        /// <summary>
        /// Метод переадресации при успешной оплате. Допускаются GET и POST.
        /// </summary>
        public string SuccessUrl2Method { get; set; } = "GET";

        /// <summary>
        /// Адрес переадресации при неуспешной оплате.
        /// </summary>
        public Uri FailUrl2 { get; set; }

        /// <summary>
        /// Метод переадресации при неуспешной оплате. Допускаются GET и POST.
        /// </summary>
        public string FailUrl2Method { get; set; } = "GET";

        public RobokassaOptions(string shopName, string password1, string password2)
        {
            ShopName = shopName;
            Password1 = password1;
            Password2 = password2;
        }

        public RobokassaOptions()
        {
        }
    }
}
