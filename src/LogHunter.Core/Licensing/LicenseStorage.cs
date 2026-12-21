using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace LogHunter.Core.Licensing;

public static class DeviceIdProvider
{
    /// <summary>Stable, non-reversible device identifier derived from the Windows MachineGuid.</summary>
    public static string GetDeviceId()
    {
        var raw = "";
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            raw = key?.GetValue("MachineGuid") as string ?? "";
        }
        catch (Exception)
        {
            raw = "";
        }
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = Environment.MachineName + "|" + Environment.UserName;
        }
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("loghunter-device|" + raw));
        return Convert.ToHexString(hash).ToLowerInvariant()[..32];
    }

    public static string GetDeviceName() => Environment.MachineName;
    public static string GetOsVersion() => Environment.OSVersion.VersionString;
}

/// <summary>Stores the license token locally, encrypted with Windows DPAPI (current user).</summary>
public sealed class LicenseStorage
{
    private const string Prefix = "dpapi:";
    private const string PlainPrefix = "plain:";
    private readonly string _path;

    public LicenseStorage(string? path = null) => _path = path ?? AppPaths.LicensePath;

    public StoredLicense? Load()
    {
        try
        {
            if (!File.Exists(_path)) return null;
            var text = File.ReadAllText(_path).Trim();
            var json = Unprotect(text);
            return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<StoredLicense>(json, Json.Options);
        }
        catch (Exception ex)
        {
            Log.Warn("License storage could not be read: " + ex.Message);
            return null;
        }
    }

    public void Save(StoredLicense license)
    {
        try
        {
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(license, Json.Options);
            File.WriteAllText(_path, Protect(json), Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Log.Warn("License storage could not be written: " + ex.Message);
        }
    }

    public void Clear()
    {
        try
        {
            if (File.Exists(_path)) File.Delete(_path);
        }
        catch (Exception ex)
        {
            Log.Warn("License storage could not be cleared: " + ex.Message);
        }
    }

    private static string Protect(string plaintext)
    {
        if (!OperatingSystem.IsWindows()) return PlainPrefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(plaintext));
        var bytes = Encoding.UTF8.GetBytes(plaintext);
        var protectedBytes = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
        return Prefix + Convert.ToBase64String(protectedBytes);
    }

    private static string Unprotect(string stored)
    {
        if (stored.StartsWith(Prefix, StringComparison.Ordinal))
        {
            var bytes = Convert.FromBase64String(stored[Prefix.Length..]);
            var plain = ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        if (stored.StartsWith(PlainPrefix, StringComparison.Ordinal))
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(stored[PlainPrefix.Length..]));
        }
        // Legacy/plain JSON file: accept it, it will be re-protected on the next save.
        return stored;
    }
}
