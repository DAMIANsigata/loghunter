using System.Text;

namespace LogHunter.Core.Licensing;

public static class Base64Url
{
    public static string Encode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] Decode(string text)
    {
        var s = text.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
        }
        return Convert.FromBase64String(s);
    }

    public static string EncodeString(string text) => Encode(Encoding.UTF8.GetBytes(text));
    public static string DecodeString(string text) => Encoding.UTF8.GetString(Decode(text));
}

public enum LicenseTier
{
    Free = 0,
    ProLifetime = 1,
    ProSubscription = 2
}

/// <summary>Claims inside the signed license token issued by the licensing server.</summary>
public sealed class LicenseClaims
{
    public int V { get; set; } = 1;
    public string Lid { get; set; } = "";
    public string KeyMask { get; set; } = "";
    public string Plan { get; set; } = "lifetime";
    public string Prod { get; set; } = "loghunter";
    public string Did { get; set; } = "";
    public long Iat { get; set; }
    public long? Nbf { get; set; }
    public long? Exp { get; set; }
    public long Grace { get; set; }
    public string[] Feats { get; set; } = Array.Empty<string>();
    public string? Email { get; set; }
    public string Status { get; set; } = "active";
    public int? DevicesActive { get; set; }
    public int? MaxDevices { get; set; }

    public DateTimeOffset IssuedAt => DateTimeOffset.FromUnixTimeSeconds(Iat);
    public DateTimeOffset? ExpiresAt => Exp.HasValue ? DateTimeOffset.FromUnixTimeSeconds(Exp.Value) : null;
    public DateTimeOffset GraceUntil => DateTimeOffset.FromUnixTimeSeconds(Grace);
}

/// <summary>Snapshot of the licensing state used by the UI and the feature gate.</summary>
public sealed class LicenseState
{
    public LicenseTier Tier { get; set; } = LicenseTier.Free;
    public bool IsPro => Tier != LicenseTier.Free;
    public string Plan { get; set; } = "free";
    public string? LicenseId { get; set; }
    public string? LicenseKeyMasked { get; set; }
    public string? Email { get; set; }
    public DateTimeOffset? ActivatedAtUtc { get; set; }
    public DateTimeOffset? SubscriptionExpiresUtc { get; set; }
    public DateTimeOffset? GraceUntilUtc { get; set; }
    public DateTimeOffset? LastValidatedUtc { get; set; }
    public bool OfflineGraceActive { get; set; }
    public bool SignatureValid { get; set; }
    public bool ClockRollbackDetected { get; set; }
    public int? DevicesActive { get; set; }
    public int MaxDevices { get; set; }
    public string StatusMessage { get; set; } = "Free edition – no license activated.";
    public string? ErrorCode { get; set; }

    public static LicenseState Free(string message, string? errorCode = null) => new()
    {
        Tier = LicenseTier.Free,
        Plan = "free",
        StatusMessage = message,
        ErrorCode = errorCode
    };
}

public sealed class LicenseOperationResult
{
    public bool Ok { get; set; }
    public string Message { get; set; } = "";
    public string? ErrorCode { get; set; }
    public bool ServerUnavailable { get; set; }

    public static LicenseOperationResult Success(string message) => new() { Ok = true, Message = message };
    public static LicenseOperationResult Failure(string code, string message, bool offline = false) =>
        new() { Ok = false, ErrorCode = code, Message = message, ServerUnavailable = offline };
}

/// <summary>What the client stores locally between sessions (DPAPI-protected).</summary>
public sealed class StoredLicense
{
    public string? Token { get; set; }
    public string? LicenseKeyMasked { get; set; }
    public string? Email { get; set; }
    public DateTimeOffset? LastValidatedUtc { get; set; }
    /// <summary>Highest wall-clock time seen – used to detect clock rollback.</summary>
    public DateTimeOffset MaxSeenUtc { get; set; } = DateTimeOffset.MinValue;
}

/// <summary>Response envelope returned by the licensing server.</summary>
public sealed class ServerResponse
{
    public bool Ok { get; set; }
    public string? Token { get; set; }
    public string? Error { get; set; }
    public string? Message { get; set; }
    public string? Status { get; set; }
    public string? Plan { get; set; }
    public long? ExpiresAt { get; set; }
    public int? DevicesActive { get; set; }
    public int? MaxDevices { get; set; }
    public string? Email { get; set; }
}
