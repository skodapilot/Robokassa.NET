using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Web;
using Robokassa.NET.Models;

namespace Robokassa.NET
{
    /// <summary>
    /// Формирует подписанную ссылку или POST-форму для оплаты.
    /// </summary>
    public class RobokassaService : IRobokassaService, IRobokassaPaymentFormService
    {
        private readonly RobokassaOptions _options;
        private readonly bool _isTestEnv;

        /// <summary>
        /// Создаёт сервис запуска оплаты для магазина и выбранного режима.
        /// </summary>
        public RobokassaService(RobokassaOptions options, bool isTestEnv)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _isTestEnv = isTestEnv;
        }

        /// <inheritdoc />
        public PaymentUrl GenerateAuthLink(decimal totalAmount, int invoiceId,
            RobokassaReceiptRequest receipt, CustomShpParameters customShpParameters) =>
            GenerateAuthLink(totalAmount, (long)invoiceId, receipt, customShpParameters);

        /// <summary>
        /// Формирует подписанную ссылку для 64-разрядного номера счёта.
        /// </summary>
        public PaymentUrl GenerateAuthLink(decimal totalAmount, long invoiceId,
            RobokassaReceiptRequest receipt = null, CustomShpParameters customShpParameters = null)
        {
            var fields = BuildPaymentFields(totalAmount, invoiceId, receipt, customShpParameters, "MrchLogin", "isTest");
            var query = string.Join("&", fields.Select(field =>
            {
                var value = field.Key == "ResultUrl2" || field.Key == "SuccessUrl2" || field.Key == "FailUrl2"
                    ? Uri.EscapeDataString(field.Value)
                    : HttpUtility.UrlEncode(field.Value);
                return $"{HttpUtility.UrlEncode(field.Key)}={value}";
            }));
            var endpoint = new UriBuilder(GetHttpUrl(_options.PaymentEndpoint, nameof(_options.PaymentEndpoint)));
            endpoint.Query = endpoint.Query.Length <= 1 ? query : endpoint.Query.Substring(1) + "&" + query;
            return new PaymentUrl(endpoint.Uri.AbsoluteUri);
        }

        /// <inheritdoc />
        public PaymentForm GeneratePaymentForm(decimal totalAmount, int invoiceId,
            RobokassaReceiptRequest receipt = null, CustomShpParameters shpParameters = null) =>
            GeneratePaymentForm(totalAmount, (long)invoiceId, receipt, shpParameters);

        /// <summary>
        /// Формирует подписанную POST-форму для 64-разрядного номера счёта.
        /// </summary>
        public PaymentForm GeneratePaymentForm(decimal totalAmount, long invoiceId,
            RobokassaReceiptRequest receipt = null, CustomShpParameters shpParameters = null)
        {
            if (receipt != null &&
                (receipt.Items == null || receipt.Items.Count == 0 || receipt.TotalPrice != totalAmount ||
                 decimal.Round(totalAmount, 2) != totalAmount))
            {
                throw new ArgumentException("The receipt must contain items and match the payment total.", nameof(receipt));
            }

            return new PaymentForm(GetHttpUrl(_options.PaymentEndpoint, nameof(_options.PaymentEndpoint)),
                BuildPaymentFields(totalAmount, invoiceId, receipt, shpParameters, "MerchantLogin", "IsTest"));
        }

        private List<KeyValuePair<string, string>> BuildPaymentFields(decimal totalAmount, long invoiceId,
            RobokassaReceiptRequest receipt, CustomShpParameters shpParameters, string shopField, string testField)
        {
            var amount = totalAmount.ToString("0.00", CultureInfo.InvariantCulture);
            var invoice = invoiceId.ToString(CultureInfo.InvariantCulture);
            var modifiers = new Dictionary<string, string>(StringComparer.Ordinal);

            var fields = new List<KeyValuePair<string, string>>();
            if (_isTestEnv)
                fields.Add(new KeyValuePair<string, string>(testField, "1"));

            fields.Add(new KeyValuePair<string, string>(shopField, _options.ShopName));
            fields.Add(new KeyValuePair<string, string>("InvId", invoice));
            fields.Add(new KeyValuePair<string, string>("OutSum", amount));

            if (receipt != null)
            {
                var encodedReceipt = receipt.ToString();
                modifiers.Add("Receipt", encodedReceipt);
                fields.Add(new KeyValuePair<string, string>("Receipt", encodedReceipt));
            }

            AddUrl("ResultUrl2", _options.ResultUrl2);
            AddRedirect("SuccessUrl2", _options.SuccessUrl2, _options.SuccessUrl2Method);
            AddRedirect("FailUrl2", _options.FailUrl2, _options.FailUrl2Method);

            var customFields = new List<KeyValuePair<string, string>>();
            if (shpParameters != null)
            {
                foreach (var parameter in shpParameters.GetParameters)
                {
                    customFields.Add(new KeyValuePair<string, string>(parameter.Key, HttpUtility.UrlEncode(parameter.Value)));
                }
            }

            fields.AddRange(customFields);
            var signature = RobokassaPaymentSignature.CreateStartSignature(
                _options.ShopName, amount, invoice, _options.Password1, _options.HashAlgorithm, modifiers, customFields);
            fields.Add(new KeyValuePair<string, string>("SignatureValue", signature));
            fields.Add(new KeyValuePair<string, string>("Culture", "ru"));

            return fields;

            void AddUrl(string name, Uri url)
            {
                if (url == null)
                    return;

                var value = GetHttpUrl(url, name);
                fields.Add(new KeyValuePair<string, string>(name, value));
                modifiers.Add(name, Uri.EscapeDataString(value));
            }

            void AddRedirect(string name, Uri url, string method)
            {
                if (url == null)
                    return;

                AddUrl(name, url);
                var methodName = name + "Method";
                var value = string.IsNullOrWhiteSpace(method) ? "GET" : method.Trim().ToUpperInvariant();
                if (value != "GET" && value != "POST")
                    throw new InvalidOperationException($"Robokassa {methodName} must be GET or POST.");

                fields.Add(new KeyValuePair<string, string>(methodName, value));
                modifiers.Add(methodName, value);
            }
        }

        private static string GetHttpUrl(Uri url, string name)
        {
            if (url == null || !url.IsAbsoluteUri || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp))
                throw new InvalidOperationException($"Robokassa {name} must be an absolute HTTP or HTTPS URL.");

            return url.AbsoluteUri;
        }
    }
}
