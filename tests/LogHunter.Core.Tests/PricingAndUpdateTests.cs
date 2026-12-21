using System.Net;
using System.Text;
using System.Text.Json;
using LogHunter.Core;
using LogHunter.Core.Pricing;
using LogHunter.Core.Update;

namespace LogHunter.Core.Tests;

public class PricingAndUpdateTests : IDisposable
{
    private readonly string _tempDir;

    public PricingAndUpdateTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "loghunter-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        AppPaths.SetDataDirectory(_tempDir);
    }

    public void Dispose()
    {
        AppPaths.SetDataDirectory(null);
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    [Fact]
    public void Bundled_pricing_has_the_expected_plans_and_prices()
    {
        var config = PricingService.LoadBundled();
        Assert.Equal("EUR", config.Currency);
        Assert.Equal(4, config.Plans.Count);

        var free = config.Plans.Single(p => p.Id == "free");
        Assert.Equal(0m, free.Price);

        var lifetime = config.Plans.Single(p => p.Id == "pro_lifetime");
        Assert.Equal(29.99m, lifetime.Price);
        Assert.Equal("one_time", lifetime.Interval);

        var monthly = config.Plans.Single(p => p.Id == "pro_monthly");
        Assert.Equal(5.99m, monthly.Price);
        Assert.Equal("month", monthly.Interval);

        var annual = config.Plans.Single(p => p.Id == "pro_annual");
        Assert.Equal(49.99m, annual.Price);
        Assert.Equal("year", annual.Interval);

        Assert.Equal("€29.99", PricingService.FormatPrice(config, lifetime));
        Assert.Equal("€5.99", PricingService.FormatPrice(config, monthly));
        Assert.Equal("Free", PricingService.FormatPrice(config, free));
        Assert.Equal("/month", PricingService.FormatBilling(monthly));
        Assert.Equal("/year", PricingService.FormatBilling(annual));
        Assert.Equal(" one-time", PricingService.FormatBilling(lifetime));

        Assert.True(config.Features.Single(f => f.Key == FeatureKeys.EventExplorer).Free);
        Assert.False(config.Features.Single(f => f.Key == FeatureKeys.AdvancedRules).Free);
        Assert.True(config.Features.Single(f => f.Key == FeatureKeys.AdvancedRules).Pro);
        Assert.Contains(config.Plans, p => p.Features.Any(f => f.Contains("Advanced detection rules", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Local_pricing_override_changes_prices_without_a_rebuild()
    {
        var overridePath = Path.Combine(_tempDir, "pricing.json");
        var config = PricingService.LoadBundled();
        config.Plans.Single(p => p.Id == "pro_lifetime").Price = 39.99m;
        File.WriteAllText(overridePath, JsonSerializer.Serialize(config, Json.Options));

        var service = new PricingService(null, Path.Combine(_tempDir, "cache.json"), overridePath);
        var loaded = service.LoadLocal();
        Assert.Equal(39.99m, loaded.Plans.Single(p => p.Id == "pro_lifetime").Price);
        Assert.Equal("€39.99", PricingService.FormatPrice(loaded, loaded.Plans.Single(p => p.Id == "pro_lifetime")));
    }

    [Fact]
    public async Task Remote_pricing_overrides_the_bundled_copy_and_is_cached()
    {
        var config = PricingService.LoadBundled();
        config.Plans.Single(p => p.Id == "pro_monthly").Price = 7.49m;
        var json = JsonSerializer.Serialize(config, Json.Options);

        using var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }));
        var cachePath = Path.Combine(_tempDir, "pricing-cache.json");
        var service = new PricingService(http, cachePath, Path.Combine(_tempDir, "no-override.json"));
        var refreshed = await service.RefreshAsync();
        Assert.Equal(7.49m, refreshed.Plans.Single(p => p.Id == "pro_monthly").Price);
        Assert.True(File.Exists(cachePath));

        var offlineService = new PricingService(null, cachePath, Path.Combine(_tempDir, "no-override.json"));
        Assert.Equal(7.49m, offlineService.LoadLocal().Plans.Single(p => p.Id == "pro_monthly").Price);
    }

    [Fact]
    public void Semver_comparison_and_update_detection()
    {
        Assert.True(SemVer.TryParse("1.2.3", out var v));
        Assert.Equal(1, v.Major);
        Assert.Equal(2, v.Minor);
        Assert.Equal(3, v.Patch);
        Assert.True(SemVer.Parse("1.10.0") > SemVer.Parse("1.9.9"));
        Assert.True(SemVer.Parse("2.0.0") > SemVer.Parse("1.99.99"));
        Assert.True(SemVer.Parse("1.2.0") > SemVer.Parse("1.2.0-beta.1"));
        Assert.Equal(0, SemVer.Parse("1.2.3").CompareTo(SemVer.Parse("v1.2.3")));
        Assert.False(SemVer.TryParse("not-a-version", out _));

        Assert.True(UpdateService.IsUpdateAvailable("1.0.0", "1.0.1", "stable"));
        Assert.True(UpdateService.IsUpdateAvailable("1.0.0", "1.1.0", "stable"));
        Assert.False(UpdateService.IsUpdateAvailable("1.0.0", "1.0.0", "stable"));
        Assert.False(UpdateService.IsUpdateAvailable("1.0.1", "1.0.0", "stable"));
        Assert.False(UpdateService.IsUpdateAvailable("1.0.0", "1.1.0-beta.1", "stable"));
        Assert.True(UpdateService.IsUpdateAvailable("1.0.0", "1.1.0-beta.1", "beta"));
    }

    [Fact]
    public async Task Update_service_reads_the_release_feed_and_reports_newer_versions()
    {
        var release = new ReleaseInfo
        {
            Version = "9.9.9", Channel = "stable", Title = "LogHunter 9.9.9", Notes = "Big release",
            DownloadUrl = "https://example.invalid/LogHunter-Setup-9.9.9.exe", Sha256 = new string('a', 64),
            PublishedAt = DateTimeOffset.UtcNow, ReleaseUrl = "https://example.invalid/releases/9.9.9"
        };
        using var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(release, Json.Options), Encoding.UTF8, "application/json") }));
        var service = new UpdateService(http, Path.Combine(_tempDir, "update-cache.json"));
        var result = await service.CheckAsync("stable");
        Assert.True(result.UpdateAvailable);
        Assert.NotNull(result.Latest);
        Assert.Equal("9.9.9", result.Latest!.Version);
        Assert.Equal(64, result.Latest.Sha256.Length);
        Assert.Null(result.Error);

        var cached = service.ReadCached();
        Assert.NotNull(cached);
        Assert.True(cached!.UpdateAvailable);
    }

    [Fact]
    public async Task Update_service_fails_soft_when_the_server_is_unreachable()
    {
        using var http = new HttpClient(new StubHandler(_ => throw new HttpRequestException("offline")));
        var service = new UpdateService(http, Path.Combine(_tempDir, "update-cache.json"));
        var result = await service.CheckAsync("stable");
        Assert.False(result.UpdateAvailable);
        Assert.True(result.ServerUnavailable);
        Assert.NotNull(result.Error);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(_responder(request));
    }
}
