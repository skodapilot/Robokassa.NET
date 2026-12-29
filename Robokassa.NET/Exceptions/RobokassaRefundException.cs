using System.Net;

namespace Robokassa.NET.Exceptions
{
    /// <summary>
    /// Robokassa отклонила запрос возврата или вернула неполный ответ.
    /// </summary>
    public sealed class RobokassaRefundException : RobokassaBaseException
    {
        /// <summary>HTTP-статус ответа Robokassa.</summary>
        public HttpStatusCode StatusCode { get; }

        /// <summary>Сообщение Robokassa, если оно присутствует в ответе.</summary>
        public string GatewayMessage { get; }

        /// <summary>Исходное тело ответа Robokassa. Не включается в текст исключения.</summary>
        public string ResponseBody { get; }

        /// <summary>
        /// Сохраняет статус HTTP и сообщение шлюза отдельно от текста исключения.
        /// </summary>
        internal RobokassaRefundException(string message, HttpStatusCode statusCode, string responseBody, string gatewayMessage = null)
            : base(message)
        {
            StatusCode = statusCode;
            GatewayMessage = gatewayMessage;
            ResponseBody = responseBody;
        }
    }
}
