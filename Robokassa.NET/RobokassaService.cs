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
        private const string PaymentEndpoint = "https://auth.robokassa.ru/Merchant/Index.aspx";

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
            RobokassaReceiptRequest receipt, CustomShpParameters customShpParameters)
        {
            var fields = BuildPaymentFields(totalAmount, invoiceId, receipt, customShpParameters, "MrchLogin", "isTest");
            var query = string.Join("&", fields.Select(field =>
            {
                var value = field.Key == "ResultUrl2"
                    ? Uri.EscapeDataString(field.Value)
                    : HttpUtility.UrlEncode(field.Value);
                return $"{HttpUtility.UrlEncode(field.Key)}={value}";
            }));
            return new PaymentUrl($"{PaymentEndpoint}?{query}");
        }

        /// <inheritdoc />
        public PaymentForm GeneratePaymentForm(decimal totalAmount, int invoiceId,
            RobokassaReceiptRequest receipt = null, CustomShpParameters shpParameters = null)
        {
            if (receipt != null &&
                (receipt.Items == null || receipt.Items.Count == 0 || receipt.TotalPrice != totalAmount ||
                 decimal.Round(totalAmount, 2) != totalAmount))
            {
                throw new ArgumentException("The receipt must contain items and match the payment total.", nameof(receipt));
            }

            return new PaymentForm(PaymentEndpoint,
                BuildPaymentFields(totalAmount, invoiceId, receipt, shpParameters, "MerchantLogin", "IsTest"));
        }

        private List<KeyValuePair<string, string>> BuildPaymentFields(decimal totalAmount, int invoiceId,
            RobokassaReceiptRequest receipt, CustomShpParameters shpParameters, string shopField, string testField)
        {
            var amount = totalAmount.ToString("0.00", CultureInfo.InvariantCulture);
            var invoice = invoiceId.ToString(CultureInfo.InvariantCulture);
            var signedParts = new List<string> { _options.ShopName, amount, invoice };

            var fields = new List<KeyValuePair<string, string>>();
            if (_isTestEnv)
                fields.Add(new KeyValuePair<string, string>(testField, "1"));

            fields.Add(new KeyValuePair<string, string>(shopField, _options.ShopName));
            fields.Add(new KeyValuePair<string, string>("InvId", invoice));
            fields.Add(new KeyValuePair<string, string>("OutSum", amount));

            if (receipt != null)
            {
                var encodedReceipt = receipt.ToString();
                signedParts.Add(encodedReceipt);
                fields.Add(new KeyValuePair<string, string>("Receipt", encodedReceipt));
            }

            if (_options.ResultUrl2 != null)
            {
                var resultUrl2 = _options.ResultUrl2;
                if (!resultUrl2.IsAbsoluteUri ||
                    (resultUrl2.Scheme != Uri.UriSchemeHttps && resultUrl2.Scheme != Uri.UriSchemeHttp))
                {
                    throw new InvalidOperationException("Robokassa ResultUrl2 must be an absolute HTTP or HTTPS URL.");
                }

                fields.Add(new KeyValuePair<string, string>("ResultUrl2", resultUrl2.AbsoluteUri));
                signedParts.Add(Uri.EscapeDataString(resultUrl2.AbsoluteUri));
            }

            signedParts.Add(_options.Password1);
            if (shpParameters != null)
            {
                foreach (var parameter in shpParameters.GetParameters)
                {
                    var value = HttpUtility.UrlEncode(parameter.Value);
                    fields.Add(new KeyValuePair<string, string>(parameter.Key, value));
                    signedParts.Add($"{parameter.Key}={value}");
                }
            }

            var signature = RobokassaSignatureHash.Compute(string.Join(":", signedParts), _options.HashAlgorithm);
            fields.Add(new KeyValuePair<string, string>("SignatureValue", signature));
            fields.Add(new KeyValuePair<string, string>("Culture", "ru"));

            return fields;
        }
    }
}
