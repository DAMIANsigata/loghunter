using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LogHunter.Core;
using LogHunter.Core.Licensing;
using LogHunter.Core.Models;

namespace LogHunter.Core.Tests;

public static class TestHelpers
{
    public static LogEvent Event(string channel, int eventId, DateTime timeUtc, string message = "", params string[] properties)
    {
        return new LogEvent
        {
            Channel = channel,
            EventId = eventId,
            TimeCreatedUtc = timeUtc,
            Message = message,
            Properties = properties.ToList(),
            RecordId = Math.Abs(message.GetHashCode()) + 1,
            Provider = "TestProvider",
            Computer = "TEST-PC",
            Level = 4
        };
    }

    /// <summary>Builds a 4625 failed-logon event with the standard 20 properties.</summary>
    public static LogEvent FailedLogon(string user, string ip, DateTime timeUtc, string logonType = "3")
    {
        var p = new string[20];
        for (var i = 0; i < p.Length; i++) p[i] = "-";
        p[1] = "SYSTEM"; p[2] = "NT AUTHORITY"; p[3] = "0x3e7"; p[4] = user; p[5] = "CONTOSO"; p[6] = "0xC000006D"; p[7] = "%%2313"; p[8] = "0xC000006A";
        p[9] = logonType; p[10] = "NtLmSsp"; p[11] = "NTLM"; p[12] = "-"; p[13] = "-"; p[14] = "-"; p[15] = "0"; p[16] = "0x0"; p[17] = "-";
        p[18] = ip; p[19] = "0";
        return Event("Security", 4625, timeUtc, $"An account failed to log on. Account Name: {user} Source Network Address: {ip}", p);
    }

    public static LogEvent SuccessfulLogon(string user, string ip, DateTime timeUtc, string logonType = "3")
    {
        var p = new string[21];
        for (var i = 0; i < p.Length; i++) p[i] = "-";
        p[1] = "SYSTEM"; p[2] = "NT AUTHORITY"; p[3] = "0x3e7"; p[4] = "S-1-5-18"; p[5] = user; p[6] = "CONTOSO"; p[7] = "0x0";
        p[8] = logonType; p[9] = "NtLmSsp"; p[10] = "NTLM"; p[11] = "-"; p[12] = "-"; p[13] = "-"; p[14] = "-"; p[15] = "0"; p[16] = "0x0"; p[17] = "-";
        p[18] = ip; p[19] = "0";
        return Event("Security", 4624, timeUtc, $"An account was successfully logged on. Account Name: {user} Source Network Address: {ip}", p);
    }

    public static LogEvent EventWithProps(string channel, int eventId, DateTime timeUtc, IEnumerable<string> properties)
        => Event(channel, eventId, timeUtc, "", properties.ToArray());

    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "LogHunter.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found (LogHunter.sln).");
    }

    public static string ServerPrivateKeyPem => File.ReadAllText(Path.Combine(RepoRoot(), "server", "keys", "license-private-key.pem"));

    public static string SignToken(LicenseClaims claims, string privateKeyPem, bool tamper = false)
    {
        var json = JsonSerializer.Serialize(claims, Json.Options);
        var payload = Base64Url.EncodeString(json);
        using var ecdsa = ECDsa.Create();
        ecdsa.ImportFromPem(privateKeyPem);
        var sig = ecdsa.SignData(Encoding.ASCII.GetBytes(payload), HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        var token = payload + "." + Base64Url.Encode(sig);
        if (tamper)
        {
            var replacement = token[..5] + (token[5] == 'A' ? 'B' : 'A') + token[6..];
            token = replacement;
        }
        return token;
    }

    public static (string PrivatePem, string PublicPem) GenerateKeyPair()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (ecdsa.ExportPkcs8PrivateKeyPem(), ecdsa.ExportSubjectPublicKeyInfoPem());
    }

    public static LicenseClaims Claims(string deviceId, string plan = "lifetime", DateTimeOffset? now = null, DateTimeOffset? expires = null, TimeSpan? grace = null, string status = "active")
    {
        var t = now ?? DateTimeOffset.UtcNow;
        return new LicenseClaims
        {
            V = 1,
            Lid = "lic_test_0001",
            KeyMask = "LH-PRO-****-****-****-7K2Q",
            Plan = plan,
            Prod = "loghunter",
            Did = deviceId,
            Iat = t.ToUnixTimeSeconds(),
            Nbf = t.AddMinutes(-1).ToUnixTimeSeconds(),
            Exp = expires?.ToUnixTimeSeconds(),
            Grace = (plan == "subscription" && expires.HasValue
                ? expires.Value + (grace ?? TimeSpan.FromDays(14))
                : t + (grace ?? TimeSpan.FromDays(30))).ToUnixTimeSeconds(),
            Feats = new[] { "advanced_rules", "event_correlation", "continuous_monitoring", "pdf_reporting", "custom_rules", "investigations", "rule_updates", "priority_support" },
            Email = "tester@example.com",
            Status = status,
            DevicesActive = 1,
            MaxDevices = 2
        };
    }
}
