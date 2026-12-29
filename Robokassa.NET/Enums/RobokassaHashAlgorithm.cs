namespace Robokassa.NET.Enums
{
    /// <summary>
    /// Алгоритм подписи запроса оплаты и уведомления ResultURL, выбранный в настройках магазина.
    /// </summary>
    public enum RobokassaHashAlgorithm
    {
        /// <summary>MD5, значение по умолчанию для существующих интеграций.</summary>
        Md5,
        /// <summary>SHA-1.</summary>
        Sha1,
        /// <summary>SHA-256.</summary>
        Sha256,
        /// <summary>SHA-384.</summary>
        Sha384,
        /// <summary>SHA-512.</summary>
        Sha512
    }
}
