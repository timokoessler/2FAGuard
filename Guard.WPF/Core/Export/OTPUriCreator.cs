using Guard.Core.Models;

namespace Guard.WPF.Core.Export
{
    internal class OTPUriCreator
    {
        internal static string GetUri(TOTPTokenHelper token)
        {
            DBTOTPToken dBToken = token.dBToken;
            bool hasIssuer = !string.IsNullOrEmpty(dBToken.Issuer);
            string uri = "otpauth://totp/";

            if (hasIssuer)
            {
                uri += Uri.EscapeDataString(dBToken.Issuer);
                if (token.Username != null)
                {
                    uri += $":{Uri.EscapeDataString(token.Username)}";
                }
            }
            else
            {
                // The label must not be empty
                uri += Uri.EscapeDataString(token.Username ?? "???");
            }

            uri += $"?secret={token.DecryptedSecret}";
            if (hasIssuer)
            {
                uri += $"&issuer={Uri.EscapeDataString(dBToken.Issuer)}";
            }

            string? algo = dBToken.Algorithm?.ToString();
            if (algo != null)
            {
                uri += $"&algorithm={algo.ToUpperInvariant()}";
            }

            if (dBToken.Digits != null)
            {
                uri += $"&digits={dBToken.Digits}";
            }

            if (dBToken.Period != null)
            {
                uri += $"&period={dBToken.Period}";
            }
            return uri;
        }
    }
}
