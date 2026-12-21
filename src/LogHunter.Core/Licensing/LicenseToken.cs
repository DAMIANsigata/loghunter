using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LogHunter.Core.Licensing;

/// <summary>
/// Verifies license tokens issued by the licensing server.
/// Token format: base64url(payload JSON) + "." + base64url(ECDSA P-256 / SHA-256 signature over the payload part).
/// Only the PUBLIC key is embedded in the desktop app; the private key never leaves the server.
/// </summary>
public static class LicenseToken
{
    private static readonly Regex TokenShape = new("^[A-Za-z0-9_-]+\\.[A-Za-z0-9_-]+$", RegexOptions.Compiled);

    public static bool TryVerify(string? token, out LicenseClaims? claims, out string error, string? publicKeyPem = null)
    {
        claims = null;
        error = "";
        if (string.IsNullOrWhiteSpace(token))
        {
            error = "No license token was provided.";
            return false;
        }
        token = token.Trim();
        if (!TokenShape.IsMatch(token))
        {
            error = "The license token is malformed.";
            return false;
        }

        var dot = token.IndexOf('.');
        var payloadPart = token[..dot];
        var signaturePart = token[(dot + 1)..];
        try
        {
            var signature = Base64Url.Decode(signaturePart);
            var signedData = Encoding.ASCII.GetBytes(payloadPart);
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(publicKeyPem ?? Detection.RuleCatalog.PublicKeyPem);
            if (!ecdsa.VerifyData(signedData, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence))
            {
                error = "The license token signature is not valid.";
                return false;
            }

            var json = Encoding.UTF8.GetString(Base64Url.Decode(payloadPart));
            var parsed = JsonSerializer.Deserialize<LicenseClaims>(json, Json.Options);
            if (parsed == null || parsed.V != 1 || !string.Equals(parsed.Prod, "loghunter", StringComparison.OrdinalIgnoreCase))
            {
                error = "The license token has unexpected content.";
                return false;
            }
            claims = parsed;
            return true;
        }
        catch (FormatException)
        {
            error = "The license token is malformed.";
            return false;
        }
        catch (Exception ex)
        {
            error = "The license token could not be verified: " + ex.Message;
            return false;
        }
    }
}
