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
