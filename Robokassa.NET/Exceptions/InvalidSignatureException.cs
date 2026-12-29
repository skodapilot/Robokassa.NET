namespace Robokassa.NET.Exceptions
{
    /// <summary>
    /// Подпись уведомления Robokassa не прошла проверку.
    /// </summary>
    public class InvalidSignatureException : RobokassaBaseException
    {
        /// <summary>
        /// Создаёт ошибку проверки подписи.
        /// </summary>
        public InvalidSignatureException() : base("Robokassa signature validation failed.")
        {
        }

        /// <summary>
        /// Создаёт ошибку проверки подписи для вызовов существующего API.
        /// </summary>
        public InvalidSignatureException(string expectedSignature, string invalidSignature) : this()
        {
        }
    }
}
