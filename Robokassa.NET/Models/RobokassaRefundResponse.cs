using System.Net;

namespace Robokassa.NET.Models
{
    /// <summary>
    /// Успешный ответ API возвратов с данными, которые можно использовать для аудита.
    /// </summary>
    public sealed class RobokassaRefundResponse<T>
    {
        /// <summary>Проверенный идентификатор или статус возврата.</summary>
        public T Value { get; }

        /// <summary>HTTP-статус ответа Robokassa.</summary>
        public HttpStatusCode StatusCode { get; }

        /// <summary>Исходное тело ответа Robokassa.</summary>
        public string ResponseBody { get; }

        internal RobokassaRefundResponse(T value, HttpStatusCode statusCode, string responseBody)
        {
            Value = value;
            StatusCode = statusCode;
            ResponseBody = responseBody;
        }
    }
}
