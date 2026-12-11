namespace Livumile.Models
{
    public class PayFastSettings
    {
        public string MerchantId { get; set; } = string.Empty;

        public string MerchantKey { get; set; } = string.Empty;

        public string Passphrase { get; set; } = string.Empty;

        public string ProcessUrl { get; set; } =
            "https://sandbox.payfast.co.za/eng/process";
    }
}