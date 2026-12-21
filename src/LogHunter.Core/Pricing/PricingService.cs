using System.Globalization;
using System.Text.Json;
using LogHunter.Core.Detection;

namespace LogHunter.Core.Pricing;

public sealed class PricingPlan
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Edition { get; set; } = "pro";
    public decimal Price { get; set; }
    public string Interval { get; set; } = "one_time";
    public string Badge { get; set; } = "";
    public string Tagline { get; set; } = "";
    public List<string> Features { get; set; } = new();
    public string CheckoutUrl { get; set; } = "";
    public int MaxDevices { get; set; }
}

public sealed class FeatureRow
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public bool Free { get; set; }
    public bool Pro { get; set; }
}

public sealed class PricingConfig
{
    public int Version { get; set; }
    public string UpdatedAt { get; set; } = "";
    public string Currency { get; set; } = "EUR";
    public string PriceNote { get; set; } = "";
    public string MerchantNote { get; set; } = "";
    public List<PricingPlan> Plans { get; set; } = new();
    public List<FeatureRow> Features { get; set; } = new();
}

/// <summary>
/// Pricing is data, not code: the app reads it from (1) the licensing server, (2) a local
/// pricing.json override in the data folder, (3) the last cached copy, (4) the built-in defaults.
/// Changing prices never requires rebuilding the application.
/// </summary>
public sealed class PricingService
{
    private readonly HttpClient? _http;
    private readonly string _cachePath;
    private readonly string _overridePath;
    private PricingConfig? _current;
    private DateTimeOffset _remoteFetchedAt = DateTimeOffset.MinValue;

    private sealed class CacheEnvelope
    {
        public DateTimeOffset FetchedAtUtc { get; set; }
        public PricingConfig? Config { get; set; }
    }

    public PricingService(HttpClient? http = null, string? cachePath = null, string? overridePath = null)
    {
        _http = http;
        _cachePath = cachePath ?? AppPaths.PricingCachePath;
        _overridePath = overridePath ?? Path.Combine(AppPaths.DataDirectory, "pricing.json");
    }

    public PricingConfig Current => _current ??= LoadLocal();

    /// <summary>Returns the best available pricing configuration synchronously (no network).</summary>
    public PricingConfig LoadLocal()
    {
        if (_current != null) return _current;

        // Local override file (lets an administrator or reseller change prices without a rebuild).
        var fromOverride = TryReadFile(_overridePath);
        if (fromOverride != null) return _current = fromOverride;

        // Cached copy from the last successful remote fetch.
        try
        {
            if (File.Exists(_cachePath))
            {
                var envelope = JsonSerializer.Deserialize<CacheEnvelope>(File.ReadAllText(_cachePath), Json.Options);
                if (envelope?.Config != null && envelope.Config.Plans.Count > 0)
                {
                    _remoteFetchedAt = envelope.FetchedAtUtc;
                    return _current = envelope.Config;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warn("Pricing cache could not be read: " + ex.Message);
        }

        return _current = LoadBundled();
    }

    public static PricingConfig LoadBundled()
    {
        var config = JsonSerializer.Deserialize<PricingConfig>(RuleCatalog.PricingJson, Json.Options) ?? new PricingConfig();
        return config;
    }

    private static PricingConfig? TryReadFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var config = JsonSerializer.Deserialize<PricingConfig>(File.ReadAllText(path), Json.Options);
            return config != null && config.Plans.Count > 0 ? config : null;
        }
        catch (Exception ex)
        {
            Log.Warn($"Pricing file {path} could not be read: {ex.Message}");
            return null;
        }
    }

    /// <summary>Fetches pricing from the licensing server. Falls back silently to the cached/bundled values.</summary>
    public async Task<PricingConfig> RefreshAsync(CancellationToken ct = default)
    {
        if (_http == null) return Current;
        try
        {
            using var resp = await _http.GetAsync(AppConfig.ApiBaseUrl + "/v1/pricing", ct).ConfigureAwait(false);
            if (resp.IsSuccessStatusCode)
            {
                var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                var config = JsonSerializer.Deserialize<PricingConfig>(json, Json.Options);
                if (config != null && config.Plans.Count > 0)
                {
                    _current = config;
                    _remoteFetchedAt = DateTimeOffset.UtcNow;
                    TryWriteCache(new CacheEnvelope { FetchedAtUtc = _remoteFetchedAt, Config = config });
                    return config;
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Log.Warn("Remote pricing could not be fetched: " + ex.Message);
        }
        return Current;
    }

    private void TryWriteCache(CacheEnvelope envelope)
    {
        try
        {
            var dir = Path.GetDirectoryName(_cachePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(_cachePath, JsonSerializer.Serialize(envelope, Json.Options));
        }
        catch (Exception ex)
        {
            Log.Warn("Pricing cache could not be written: " + ex.Message);
        }
    }

    public static string FormatPrice(PricingConfig config, PricingPlan plan)
    {
        if (plan.Price <= 0) return "Free";
        var symbol = config.Currency.ToUpperInvariant() switch
        {
            "EUR" => "€",
            "USD" => "$",
            "GBP" => "£",
            _ => config.Currency + " "
        };
        var number = plan.Price == Math.Truncate(plan.Price)
            ? plan.Price.ToString("0", CultureInfo.InvariantCulture)
            : plan.Price.ToString("0.00", CultureInfo.InvariantCulture);
        return symbol + number;
    }

    public static string FormatBilling(PricingPlan plan) => plan.Interval switch
    {
        "month" => "/month",
        "year" => "/year",
        "one_time" => " one-time",
        _ => ""
    };
}
