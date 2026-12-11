using Livumile.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Livumile.Services
{
    public class PayFastService
    {
        private readonly PayFastSettings _settings;
        private readonly IHttpClientFactory _httpClientFactory;

        public PayFastService(
            IOptions<PayFastSettings> options,
            IHttpClientFactory httpClientFactory)
        {
            _settings = options.Value;
            _httpClientFactory = httpClientFactory;
        }

        // Generate payment information for PayFast checkout.
        public Dictionary<string, string> CreatePaymentData(
            string paymentReference,
            decimal amount,
            string itemName,
            string returnUrl,
            string cancelUrl,
            string notifyUrl)
        {
            if (string.IsNullOrWhiteSpace(_settings.MerchantId) ||
                string.IsNullOrWhiteSpace(_settings.MerchantKey))
            {
                throw new InvalidOperationException(
                    "PayFast merchant credentials are missing.");
            }

            if (amount <= 0)
            {
                throw new ArgumentException(
                    "Payment amount must be greater than zero.");
            }

            var paymentData = new Dictionary<string, string>
            {
                { "merchant_id", _settings.MerchantId },
                { "merchant_key", _settings.MerchantKey },
                { "return_url", returnUrl },
                { "cancel_url", cancelUrl },
                { "notify_url", notifyUrl },
                { "m_payment_id", paymentReference },
                {
                    "amount",
                    amount.ToString(
                        "0.00",
                        CultureInfo.InvariantCulture)
                },
                { "item_name", itemName }
            };

            paymentData["signature"] =
                GenerateSignature(paymentData);

            return paymentData;
        }

        // Generate PayFast checkout signature.
        private string GenerateSignature(
            Dictionary<string, string> paymentData)
        {
            var parameterString = string.Join("&",
                paymentData
                    .Where(p => !string.IsNullOrWhiteSpace(p.Value))
                    .Select(p =>
                        $"{p.Key}={WebUtility.UrlEncode(p.Value.Trim())}"));

            if (!string.IsNullOrWhiteSpace(_settings.Passphrase))
            {
                parameterString += "&passphrase=" +
                    WebUtility.UrlEncode(_settings.Passphrase.Trim());
            }

            var hash = MD5.HashData(
                Encoding.UTF8.GetBytes(parameterString));

            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        // Build the ITN parameter string in received order.
        // Stop when the signature field is reached.
        private string BuildITNParameterString(
            IFormCollection form)
        {
            var parameters = new List<string>();

            foreach (var key in form.Keys)
            {
                if (string.Equals(
                    key,
                    "signature",
                    StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                var value = form[key].ToString();

                parameters.Add(
                    $"{key}={WebUtility.UrlEncode(value)}");
            }

            return string.Join("&", parameters);
        }

        // Verify the ITN security signature.
        public bool VerifyITNSignature(IFormCollection form)
        {
            if (!form.TryGetValue(
                    "signature",
                    out var suppliedSignature))
            {
                return false;
            }

            var signature = suppliedSignature.ToString().Trim();

            if (signature.Length != 32)
            {
                return false;
            }

            var parameterString =
                BuildITNParameterString(form);

            if (!string.IsNullOrWhiteSpace(_settings.Passphrase))
            {
                parameterString += "&passphrase=" +
                    WebUtility.UrlEncode(_settings.Passphrase.Trim());
            }

            var hash = MD5.HashData(
                Encoding.UTF8.GetBytes(parameterString));

            var expectedSignature =
                Convert.ToHexString(hash).ToLowerInvariant();

            return CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(expectedSignature),
                Encoding.ASCII.GetBytes(signature.ToLowerInvariant()));
        }

        // Select the correct PayFast validation endpoint.
        private string GetValidationUrl()
        {
            if (!Uri.TryCreate(
                _settings.ProcessUrl,
                UriKind.Absolute,
                out var processUri))
            {
                throw new InvalidOperationException(
                    "Invalid PayFast ProcessUrl configuration.");
            }

            if (processUri.Host.Equals(
                "sandbox.payfast.co.za",
                StringComparison.OrdinalIgnoreCase))
            {
                return "https://sandbox.payfast.co.za/eng/query/validate";
            }

            if (processUri.Host.Equals(
                "www.payfast.co.za",
                StringComparison.OrdinalIgnoreCase))
            {
                return "https://www.payfast.co.za/eng/query/validate";
            }

            throw new InvalidOperationException(
                "Unrecognised PayFast payment gateway.");
        }

        // Confirm the ITN directly with PayFast.
        public async Task<bool> ValidateITNAsync(
            IFormCollection form,
            CancellationToken cancellationToken = default)
        {
            if (!VerifyITNSignature(form))
            {
                return false;
            }

            var parameterString =
                BuildITNParameterString(form);

            var validationUrl = GetValidationUrl();

            var client = _httpClientFactory.CreateClient();

            using var content = new StringContent(
                parameterString,
                Encoding.UTF8,
                "application/x-www-form-urlencoded");

            using var response = await client.PostAsync(
                validationUrl,
                content,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            var responseText =
                await response.Content.ReadAsStringAsync(
                    cancellationToken);

            return responseText.Trim() == "VALID";
        }

        // PayFast checkout URL.
        public string ProcessUrl => _settings.ProcessUrl;
    }
}
