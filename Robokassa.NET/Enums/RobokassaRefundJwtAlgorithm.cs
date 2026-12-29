namespace Robokassa.NET.Enums
{
    /// <summary>
    /// Алгоритм JWT для запроса создания возврата.
    /// </summary>
    public enum RobokassaRefundJwtAlgorithm
    {
        /// <summary>HMAC с SHA-256, значение по умолчанию.</summary>
        Hs256,
        /// <summary>HMAC с SHA-384.</summary>
        Hs384,
        /// <summary>HMAC с SHA-512.</summary>
        Hs512
    }
}
