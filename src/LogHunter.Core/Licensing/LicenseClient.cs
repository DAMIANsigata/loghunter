using System.Net.Http.Json;
using System.Text.Json;

namespace LogHunter.Core.Licensing;

public sealed class LicenseServerUnavailableException : Exception
{
    public LicenseServerUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>HTTP client for the LogHunter licensing backend. No secrets are embedded in the app.</summary>
public sealed class LicenseClient
{
    private readonly HttpClient _http;

    public LicenseClient(HttpClient http) => _http = http;

    private static string BaseUrl => AppConfig.ApiBaseUrl;

    public Task<ServerResponse> ActivateAsync(string licenseKey, string deviceId, string deviceName, CancellationToken ct = default) =>
        PostAsync("/v1/activate", new
        {
            key = licenseKey.Trim(),
            deviceId,
            deviceName,
            appVersion = AppInfo.Version,
            os = DeviceIdProvider.GetOsVersion()
        }, ct);

    public Task<ServerResponse> ValidateAsync(string token, string deviceId, CancellationToken ct = default) =>
        PostAsync("/v1/validate", new { token, deviceId, appVersion = AppInfo.Version }, ct);

    public Task<ServerResponse> DeactivateAsync(string token, string deviceId, CancellationToken ct = default) =>
        PostAsync("/v1/deactivate", new { token, deviceId }, ct);

    private async Task<ServerResponse> PostAsync(string path, object body, CancellationToken ct)
    {
        HttpResponseMessage resp;
        try
        {
            using var content = JsonContent.Create(body, options: Json.Options);
            resp = await _http.PostAsync(BaseUrl + path, content, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new LicenseServerUnavailableException("The licensing server could not be reached.", ex);
        }

        using (resp)
        {
            var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            ServerResponse? parsed = null;
            try
            {
                parsed = JsonSerializer.Deserialize<ServerResponse>(text, Json.Options);
            }
            catch (JsonException)
            {
                // Non-JSON error page from a proxy or gateway.
            }
            if (parsed != null)
            {
                if (!resp.IsSuccessStatusCode && parsed.Ok) parsed.Ok = false;
                if (string.IsNullOrEmpty(parsed.Error) && !resp.IsSuccessStatusCode) parsed.Error = "http_" + (int)resp.StatusCode;
                if (string.IsNullOrEmpty(parsed.Message) && !resp.IsSuccessStatusCode) parsed.Message = $"The licensing server returned HTTP {(int)resp.StatusCode}.";
                return parsed;
            }
            return new ServerResponse
            {
                Ok = false,
                Error = "http_" + (int)resp.StatusCode,
                Message = $"The licensing server returned HTTP {(int)resp.StatusCode} and an unexpected response."
            };
        }
    }
}
