using System.Collections.Generic;

namespace Robokassa.NET
{
    /// <summary>
    /// Проверяет подпись уведомления ResultURL по параметрам, полученным от Robokassa.
    /// </summary>
    public interface IRobokassaPaymentValidator
    {
        /// <summary>
        /// Проверяет подпись, используя исходную строку OutSum и присутствующие параметры Shp_*.
        /// </summary>
        void CheckResult(string sumString, int invId, string signatureValue,
            params KeyValuePair<string, string>[] shpParams);
    }
}
