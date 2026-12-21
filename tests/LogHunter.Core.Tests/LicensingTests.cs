using System.Net;
using System.Text;
using System.Text.Json;
using LogHunter.Core;
using LogHunter.Core.Licensing;

namespace LogHunter.Core.Tests;

public class LicensingTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _privateKey = TestHelpers.ServerPrivateKeyPem;
    private const string DeviceId = "device-under-test-0001";

    public LicensingTests()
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

    private static HttpResponseMessage JsonResponse(object body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(body, LogHunter.Core.Json.Options), Encoding.UTF8, "application/json") };

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(_responder(request));
    }

    private static LicenseClient ClientWith(Func<HttpRequestMessage, HttpResponseMessage> responder) =>
        new(new HttpClient(new StubHandler(responder)) { BaseAddress = new Uri("https://api.test.local") });

    private LicenseManager NewManager(LicenseClient client, Func<DateTimeOffset> clock)
    {
        var storage = new LicenseStorage(Path.Combine(_tempDir, "license.dat"));
        return new LicenseManager(storage, client, clock, DeviceId);
    }

    [Fact]
    public void Token_verification_accepts_a_valid_signature_and_rejects_tampering_or_other_keys()
    {
        var claims = TestHelpers.Claims(DeviceId);
        var token = TestHelpers.SignToken(claims, _privateKey);
        Assert.True(LicenseToken.TryVerify(token, out var parsed, out var error));
        Assert.NotNull(parsed);
        Assert.Equal("lic_test_0001", parsed!.Lid);
        Assert.Equal("lifetime", parsed.Plan);
        Assert.Equal(DeviceId, parsed.Did);

        Assert.False(LicenseToken.TryVerify(TestHelpers.SignToken(claims, _privateKey, tamper: true), out _, out var tamperError));
        Assert.Contains("signature", tamperError, StringComparison.OrdinalIgnoreCase);

        var (_, otherPublic) = TestHelpers.GenerateKeyPair();
        Assert.False(LicenseToken.TryVerify(token, out _, out _, otherPublic));

        Assert.False(LicenseToken.TryVerify("not-a-token", out _, out _));
        Assert.False(LicenseToken.TryVerify("", out _, out _));
    }

    [Fact]
    public void Manager_starts_in_free_mode_without_a_license()
    {
        var manager = NewManager(ClientWith(_ => JsonResponse(new { ok = true })), () => DateTimeOffset.UtcNow);
        var state = manager.Load();
        Assert.False(state.IsPro);
        Assert.Equal(LicenseTier.Free, state.Tier);
        Assert.Contains("Free", state.StatusMessage);
    }

    [Fact]
    public async Task Activation_with_a_valid_key_unlocks_pro_lifetime_and_persists_the_token()
    {
        var now = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        var manager = NewManager(ClientWith(_ => JsonResponse(new { ok = true, token = TestHelpers.SignToken(TestHelpers.Claims(DeviceId, "lifetime", now), _privateKey) })), () => now);
        manager.Load();

        var result = await manager.ActivateAsync("LH-PRO-AAAA-BBBB-CCCC-7K2Q");

        Assert.True(result.Ok);
        Assert.True(manager.State.IsPro);
        Assert.Equal(LicenseTier.ProLifetime, manager.State.Tier);
        Assert.Equal("lifetime", manager.State.Plan);
        Assert.Equal("tester@example.com", manager.State.Email);
        Assert.Equal("LH-PRO-****-****-****-7K2Q", manager.State.LicenseKeyMasked);
        Assert.Equal(2, manager.State.MaxDevices);

        var reloaded = NewManager(ClientWith(_ => JsonResponse(new { ok = true })), () => now);
        Assert.True(reloaded.Load().IsPro);
    }

    [Fact]
    public async Task Activation_failure_keeps_the_app_in_free_mode()
    {
        var now = DateTimeOffset.UtcNow;
        var manager = NewManager(ClientWith(_ => JsonResponse(new { ok = false, error = "invalid_key", message = "This license key was not found." }, HttpStatusCode.NotFound)), () => now);
        manager.Load();
        var result = await manager.ActivateAsync("LH-PRO-0000-0000-0000-0000");
        Assert.False(result.Ok);
        Assert.Equal("invalid_key", result.ErrorCode);
        Assert.False(manager.State.IsPro);
    }

    [Fact]
    public async Task Activation_reports_offline_errors_and_stays_free()
    {
        var manager = NewManager(ClientWith(_ => throw new HttpRequestException("no network")), () => DateTimeOffset.UtcNow);
        manager.Load();
        var result = await manager.ActivateAsync("LH-PRO-AAAA-BBBB-CCCC-7K2Q");
        Assert.False(result.Ok);
        Assert.True(result.ServerUnavailable);
        Assert.Equal("offline", result.ErrorCode);
        Assert.False(manager.State.IsPro);
    }

    [Fact]
    public void Subscription_state_tracks_expiry_and_grace_period()
    {
        var issued = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        var clock = issued;
        var expires = issued.AddDays(30);
        var token = TestHelpers.SignToken(TestHelpers.Claims(DeviceId, "subscription", issued, expires, TimeSpan.FromDays(14)), _privateKey);
        var manager = NewManager(ClientWith(_ => JsonResponse(new { ok = true, token })), () => clock);
        var storage = new LicenseStorage(Path.Combine(_tempDir, "license.dat"));
        storage.Save(new StoredLicense { Token = token, LastValidatedUtc = issued, MaxSeenUtc = issued });

        var active = manager.Load();
        Assert.Equal(LicenseTier.ProSubscription, active.Tier);
        Assert.False(active.OfflineGraceActive);
        Assert.Equal(expires, active.SubscriptionExpiresUtc);

        clock = expires.AddDays(3);
        var grace = manager.Refresh();
        Assert.Equal(LicenseTier.ProSubscription, grace.Tier);
        Assert.True(grace.OfflineGraceActive);
        Assert.Equal("expired_grace", grace.ErrorCode);

        clock = expires.AddDays(20);
        var expired = manager.Refresh();
        Assert.False(expired.IsPro);
        Assert.Equal("expired", expired.ErrorCode);
    }

    [Fact]
    public void Lifetime_license_requires_periodic_online_validation_after_the_grace_period()
    {
        var issued = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        var clock = issued;
        var token = TestHelpers.SignToken(TestHelpers.Claims(DeviceId, "lifetime", issued, null, TimeSpan.FromDays(30)), _privateKey);
        new LicenseStorage(Path.Combine(_tempDir, "license.dat")).Save(new StoredLicense { Token = token, LastValidatedUtc = issued, MaxSeenUtc = issued });
        var manager = NewManager(ClientWith(_ => JsonResponse(new { ok = true })), () => clock);
        Assert.True(manager.Load().IsPro);

        clock = issued.AddDays(31);
        var stale = manager.Refresh();
        Assert.False(stale.IsPro);
        Assert.Equal("validation_required", stale.ErrorCode);
        Assert.Contains("Validate now", stale.StatusMessage);
    }

    [Fact]
    public void A_token_for_another_device_does_not_unlock_pro()
    {
        var now = DateTimeOffset.UtcNow;
        var token = TestHelpers.SignToken(TestHelpers.Claims("some-other-device-id"), _privateKey);
        new LicenseStorage(Path.Combine(_tempDir, "license.dat")).Save(new StoredLicense { Token = token, MaxSeenUtc = now });
        var manager = NewManager(ClientWith(_ => JsonResponse(new { ok = true })), () => now);
        var state = manager.Load();
        Assert.False(state.IsPro);
        Assert.Equal("device_mismatch", state.ErrorCode);
    }

    [Fact]
    public async Task Offline_validation_keeps_pro_during_grace_and_reports_when_unavailable()
    {
        var issued = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        var clock = issued.AddDays(2);
        var token = TestHelpers.SignToken(TestHelpers.Claims(DeviceId, "lifetime", issued, null, TimeSpan.FromDays(30)), _privateKey);
        new LicenseStorage(Path.Combine(_tempDir, "license.dat")).Save(new StoredLicense { Token = token, LastValidatedUtc = issued, MaxSeenUtc = issued });
        var manager = NewManager(ClientWith(_ => throw new HttpRequestException("offline")), () => clock);
        manager.Load();

        var result = await manager.ValidateAsync();
        Assert.False(result.Ok);
        Assert.True(result.ServerUnavailable);
        Assert.Equal("offline", result.ErrorCode);
        Assert.True(manager.State.IsPro);
        Assert.Contains("grace period", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Online_validation_refreshes_the_token_and_increments_grace()
    {
        var issued = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        var clock = issued.AddDays(10);
        var oldToken = TestHelpers.SignToken(TestHelpers.Claims(DeviceId, "lifetime", issued, null, TimeSpan.FromDays(30)), _privateKey);
        var newToken = TestHelpers.SignToken(TestHelpers.Claims(DeviceId, "lifetime", clock, null, TimeSpan.FromDays(30)), _privateKey);
        new LicenseStorage(Path.Combine(_tempDir, "license.dat")).Save(new StoredLicense { Token = oldToken, LastValidatedUtc = issued, MaxSeenUtc = issued });
        var manager = NewManager(ClientWith(_ => JsonResponse(new { ok = true, token = newToken })), () => clock);
        manager.Load();

        var result = await manager.ValidateAsync();
        Assert.True(result.Ok);
        Assert.Equal(clock.AddDays(30), manager.State.GraceUntilUtc);
        Assert.Equal(clock, manager.State.LastValidatedUtc);
    }

    [Fact]
    public async Task Revoked_license_is_removed_and_falls_back_to_free()
    {
        var now = DateTimeOffset.UtcNow;
        var token = TestHelpers.SignToken(TestHelpers.Claims(DeviceId, "lifetime", now), _privateKey);
        new LicenseStorage(Path.Combine(_tempDir, "license.dat")).Save(new StoredLicense { Token = token, LastValidatedUtc = now, MaxSeenUtc = now });
        var manager = NewManager(ClientWith(_ => JsonResponse(new { ok = false, error = "revoked", message = "This license was revoked." }, HttpStatusCode.Forbidden)), () => now);
        manager.Load();
        Assert.True(manager.State.IsPro);

        var result = await manager.ValidateAsync();
        Assert.False(result.Ok);
        Assert.Equal("revoked", result.ErrorCode);
        Assert.False(manager.State.IsPro);
        Assert.Null(new LicenseStorage(Path.Combine(_tempDir, "license.dat")).Load()?.Token);
    }

    [Fact]
    public async Task Deactivation_clears_the_local_license()
    {
        var now = DateTimeOffset.UtcNow;
        var token = TestHelpers.SignToken(TestHelpers.Claims(DeviceId, "lifetime", now), _privateKey);
        new LicenseStorage(Path.Combine(_tempDir, "license.dat")).Save(new StoredLicense { Token = token, LastValidatedUtc = now, MaxSeenUtc = now });
        var manager = NewManager(ClientWith(_ => JsonResponse(new { ok = true })), () => now);
        manager.Load();
        var result = await manager.DeactivateAsync();
        Assert.True(result.Ok);
        Assert.False(manager.State.IsPro);
        Assert.False(manager.Load().IsPro);
    }

    [Fact]
    public void Clock_rollback_uses_the_highest_seen_time()
    {
        var issued = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        var token = TestHelpers.SignToken(TestHelpers.Claims(DeviceId, "lifetime", issued, null, TimeSpan.FromDays(30)), _privateKey);
        var storage = new LicenseStorage(Path.Combine(_tempDir, "license.dat"));
        storage.Save(new StoredLicense { Token = token, LastValidatedUtc = issued, MaxSeenUtc = issued.AddDays(40) });

        var manager = NewManager(ClientWith(_ => JsonResponse(new { ok = true })), () => issued.AddDays(1));
        var state = manager.Load();
        Assert.True(state.ClockRollbackDetected);
        Assert.False(state.IsPro);
    }

    [Fact]
    public void Device_id_is_stable_and_non_reversible()
    {
        var a = DeviceIdProvider.GetDeviceId();
        var b = DeviceIdProvider.GetDeviceId();
        Assert.Equal(a, b);
        Assert.Equal(32, a.Length);
        Assert.NotEqual(Environment.MachineName, a);
    }
}
