using System.Text.Json;

namespace LogHunter.Core.Update;

public sealed class ReleaseInfo
{
    public string Version { get; set; } = "";
    public string Channel { get; set; } = "stable";
    public string Title { get; set; } = "";
    public string Notes { get; set; } = "";
    public string DownloadUrl { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string ReleaseUrl { get; set; } = "";
    public DateTimeOffset? PublishedAt { get; set; }
    public bool Mandatory { get; set; }
    public string MinSupportedVersion { get; set; } = "";
}

public sealed class UpdateCheckResult
{
    public bool UpdateAvailable { get; set; }
    public string CurrentVersion { get; set; } = AppInfo.Version;
    public ReleaseInfo? Latest { get; set; }
    public DateTimeOffset CheckedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? Error { get; set; }
    public bool ServerUnavailable { get; set; }
}

/// <summary>Checks the licensing server's release feed for a newer version on the selected channel.</summary>
public sealed class UpdateService
{
    private readonly HttpClient? _http;
    private readonly string _cachePath;

    public UpdateService(HttpClient? http = null, string? cachePath = null)
    {
        _http = http;
        _cachePath = cachePath ?? AppPaths.UpdateCachePath;
    }

    public static bool IsUpdateAvailable(string currentVersion, string latestVersion, string channel)
    {
        if (!SemVer.TryParse(currentVersion, out var current)) return false;
        if (!SemVer.TryParse(latestVersion, out var latest)) return false;
        if (latest <= current) return false;
        if (string.Equals(channel, "stable", StringComparison.OrdinalIgnoreCase) && latest.PreRelease != null) return false;
        return true;
    }

    public async Task<UpdateCheckResult> CheckAsync(string channel, CancellationToken ct = default)
    {
        var result = new UpdateCheckResult { CurrentVersion = AppInfo.Version };
        if (_http == null)
        {
            result.Error = "Update checks are not configured.";
            return result;
        }

        try
        {
            var url = $"{AppConfig.ApiBaseUrl}/v1/releases/latest?channel={Uri.EscapeDataString(channel)}";
            using var resp = await _http.GetAsync(url, ct).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
            {
                result.Error = $"The update service returned HTTP {(int)resp.StatusCode}.";
                result.ServerUnavailable = true;
                return result;
            }
            var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var info = JsonSerializer.Deserialize<ReleaseInfo>(json, Json.Options);
            if (info == null || string.IsNullOrWhiteSpace(info.Version))
            {
                result.Error = "The update service returned an empty response.";
                return result;
            }
            result.Latest = info;
            result.UpdateAvailable = IsUpdateAvailable(AppInfo.Version, info.Version, channel);
            result.CheckedAtUtc = DateTimeOffset.UtcNow;
            TryWriteCache(result);
            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            result.Error = "The update service could not be reached.";
            result.ServerUnavailable = true;
            Log.Warn("Update check failed: " + ex.Message);
            return result;
        }
    }

    private void TryWriteCache(UpdateCheckResult result)
    {
        try
        {
            var dir = Path.GetDirectoryName(_cachePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(_cachePath, JsonSerializer.Serialize(result, Json.Options));
        }
        catch (Exception ex)
        {
            Log.Warn("Update cache could not be written: " + ex.Message);
        }
    }

    public UpdateCheckResult? ReadCached()
    {
        try
        {
            if (!File.Exists(_cachePath)) return null;
            return JsonSerializer.Deserialize<UpdateCheckResult>(File.ReadAllText(_cachePath), Json.Options);
        }
        catch
        {
            return null;
        }
    }
}
