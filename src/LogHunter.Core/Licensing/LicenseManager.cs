namespace LogHunter.Core.Licensing;

/// <summary>
/// Licensing state machine. Everything security-relevant is verified locally against the
/// embedded public key; the server refreshes the signed token and enforces device limits.
/// The app always falls back to the Free edition when no valid license is present.
/// </summary>
public sealed class LicenseManager
{
    public static readonly TimeSpan LifetimeGracePeriod = TimeSpan.FromDays(30);
    public static readonly TimeSpan SubscriptionGracePeriod = TimeSpan.FromDays(14);

    private readonly LicenseStorage _storage;
    private readonly LicenseClient _client;
    private readonly Func<DateTimeOffset> _clock;
    private readonly string _deviceId;
    private readonly object _gate = new();
    private StoredLicense? _stored;
    private LicenseClaims? _claims;

    public LicenseState State { get; private set; } = LicenseState.Free("Free edition – no license activated.");
    public event Action<LicenseState>? StateChanged;

    public string DeviceId => _deviceId;

    public LicenseManager(LicenseStorage storage, LicenseClient client, Func<DateTimeOffset>? clock = null, string? deviceId = null)
    {
        _storage = storage;
        _client = client;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _deviceId = deviceId ?? DeviceIdProvider.GetDeviceId();
    }

    /// <summary>Loads the stored license and recomputes the state. Never throws.</summary>
    public LicenseState Load()
    {
        lock (_gate)
        {
            try
            {
                _stored = _storage.Load();
            }
            catch (Exception ex)
            {
                Log.Warn("Could not load license: " + ex.Message);
                _stored = null;
            }
            return Recompute();
        }
    }

    /// <summary>Re-evaluates time-based conditions (expiry, grace period). Call periodically.</summary>
    public LicenseState Refresh() => Recompute();

    private LicenseState Recompute()
    {
        var now = _clock().ToUniversalTime();
        var rollback = false;

        if (_stored != null)
        {
            if (now > _stored.MaxSeenUtc)
            {
                _stored.MaxSeenUtc = now;
                _storage.Save(_stored);
            }
            else if (now < _stored.MaxSeenUtc - TimeSpan.FromHours(1))
            {
                // System clock moved backwards: trust the highest time we have seen.
                rollback = true;
                now = _stored.MaxSeenUtc;
            }
        }

        LicenseState state;
        _claims = null;

        if (_stored?.Token == null)
        {
            state = LicenseState.Free("Free edition – no license activated.");
        }
        else if (!LicenseToken.TryVerify(_stored.Token, out var claims, out var error) || claims == null)
        {
            state = LicenseState.Free("Free edition – the stored license could not be verified: " + error, "invalid_token");
        }
        else if (!string.Equals(claims.Did, _deviceId, StringComparison.OrdinalIgnoreCase))
        {
            state = LicenseState.Free("Free edition – this license is activated on another device.", "device_mismatch");
        }
        else if (string.Equals(claims.Status, "revoked", StringComparison.OrdinalIgnoreCase))
        {
            state = LicenseState.Free("Free edition – this license was revoked.", "revoked");
        }
        else
        {
            _claims = claims;
            var graceUntil = claims.GraceUntil;
            var expires = claims.ExpiresAt;
            var isSubscription = string.Equals(claims.Plan, "subscription", StringComparison.OrdinalIgnoreCase);
            var tier = isSubscription ? LicenseTier.ProSubscription : LicenseTier.ProLifetime;
            state = new LicenseState
            {
                Tier = tier,
                Plan = isSubscription ? "subscription" : "lifetime",
                LicenseId = claims.Lid,
                LicenseKeyMasked = MaskKey(claims.KeyMask),
                Email = claims.Email,
                ActivatedAtUtc = claims.IssuedAt,
                SubscriptionExpiresUtc = expires,
                GraceUntilUtc = graceUntil,
                LastValidatedUtc = _stored.LastValidatedUtc,
                SignatureValid = true,
                DevicesActive = claims.DevicesActive,
                MaxDevices = claims.MaxDevices ?? 2,
                ClockRollbackDetected = rollback
            };

            if (expires.HasValue && now > expires.Value)
            {
                if (now <= graceUntil)
                {
                    state.Tier = tier;
                    state.OfflineGraceActive = true;
                    state.StatusMessage = $"Your subscription expired on {expires.Value:yyyy-MM-dd}. Pro features continue during the grace period until {graceUntil:yyyy-MM-dd}.";
                    state.ErrorCode = "expired_grace";
                }
                else
                {
                    state = LicenseState.Free($"Free edition – your subscription expired on {expires.Value:yyyy-MM-dd}. Renew to re-enable Pro features.", "expired");
                    state.LicenseKeyMasked = MaskKey(claims.KeyMask);
                }
            }
            else if (now > graceUntil)
            {
                state = LicenseState.Free("Free edition – this license needs to be verified online again. Open License and press \"Validate now\".", "validation_required");
                state.LicenseKeyMasked = MaskKey(claims.KeyMask);
                state.SignatureValid = true;
            }
            else
            {
                state.OfflineGraceActive = now > claims.IssuedAt + TimeSpan.FromHours(24);
                if (isSubscription)
                {
                    state.StatusMessage = $"Pro subscription active{(expires.HasValue ? $" until {expires.Value:yyyy-MM-dd}" : "")}.";
                }
                else
                {
                    state.StatusMessage = "Pro Lifetime active.";
                }
            }
        }

        state.ClockRollbackDetected = rollback;
        State = state;
        StateChanged?.Invoke(state);
        return state;
    }

    private static string MaskKey(string? keyMask)
    {
        if (string.IsNullOrWhiteSpace(keyMask)) return "";
        return keyMask;
    }

    public async Task<LicenseOperationResult> ActivateAsync(string licenseKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(licenseKey))
        {
            return LicenseOperationResult.Failure("missing_key", "Enter a license key first.");
        }
        ServerResponse response;
        try
        {
            response = await _client.ActivateAsync(licenseKey, _deviceId, DeviceIdProvider.GetDeviceName(), ct).ConfigureAwait(false);
        }
        catch (LicenseServerUnavailableException)
        {
            return LicenseOperationResult.Failure("offline", "The licensing server could not be reached. Check your internet connection and try again. LogHunter keeps working in Free mode.", offline: true);
        }

        if (response.Ok && !string.IsNullOrEmpty(response.Token))
        {
            if (!LicenseToken.TryVerify(response.Token, out var claims, out var error) || claims == null)
            {
                return LicenseOperationResult.Failure("invalid_token", "The server response could not be verified: " + error);
            }
            if (!string.Equals(claims.Did, _deviceId, StringComparison.OrdinalIgnoreCase))
            {
                return LicenseOperationResult.Failure("device_mismatch", "The license token is bound to a different device.");
            }
            ApplyToken(response.Token, response.Email ?? claims.Email);
            return LicenseOperationResult.Success(State.IsPro ? "License activated. Thank you for supporting LogHunter!" : "License activated.");
        }

        return LicenseOperationResult.Failure(response.Error ?? "activation_failed", response.Message ?? "The license key could not be activated.");
    }

    /// <summary>Re-validates the stored token with the server. Offline failures never remove Pro while inside the grace period.</summary>
    public async Task<LicenseOperationResult> ValidateAsync(CancellationToken ct = default)
    {
        var token = _stored?.Token;
        if (string.IsNullOrEmpty(token))
        {
            return LicenseOperationResult.Failure("not_activated", "No license is activated.");
        }

        ServerResponse response;
        try
        {
            response = await _client.ValidateAsync(token, _deviceId, ct).ConfigureAwait(false);
        }
        catch (LicenseServerUnavailableException)
        {
            var state = Recompute();
            var msg = state.IsPro
                ? $"The licensing server is unavailable. Pro features remain available during the offline grace period (until {state.GraceUntilUtc:yyyy-MM-dd})."
                : "The licensing server is unavailable. LogHunter is running in Free mode.";
            return LicenseOperationResult.Failure("offline", msg, offline: true);
        }

        if (response.Ok && !string.IsNullOrEmpty(response.Token))
        {
            if (!LicenseToken.TryVerify(response.Token, out var claims, out var error) || claims == null || !string.Equals(claims.Did, _deviceId, StringComparison.OrdinalIgnoreCase))
            {
                return LicenseOperationResult.Failure("invalid_token", "The server response could not be verified.");
            }
            ApplyToken(response.Token, response.Email);
            return LicenseOperationResult.Success(State.IsPro ? "License validated." : (State.StatusMessage));
        }

        switch (response.Error)
        {
            case "revoked":
                ClearLocal();
                return LicenseOperationResult.Failure("revoked", response.Message ?? "This license has been revoked.");
            case "device_mismatch":
                ClearLocal();
                return LicenseOperationResult.Failure("device_mismatch", response.Message ?? "This license is active on the maximum number of devices. Deactivate another device first.");
            case "expired":
                // Keep the token: its signed expiry and grace period still apply locally.
                Recompute();
                return LicenseOperationResult.Failure("expired", response.Message ?? "The subscription has expired.");
            case "not_found":
            case "invalid_token":
                ClearLocal();
                return LicenseOperationResult.Failure(response.Error, response.Message ?? "The license is no longer valid.");
            default:
                return LicenseOperationResult.Failure(response.Error ?? "validation_failed", response.Message ?? "The license could not be validated.");
        }
    }

    public async Task<LicenseOperationResult> DeactivateAsync(CancellationToken ct = default)
    {
        var token = _stored?.Token;
        if (string.IsNullOrEmpty(token))
        {
            return LicenseOperationResult.Failure("not_activated", "No license is activated on this device.");
        }
        try
        {
            var response = await _client.DeactivateAsync(token, _deviceId, ct).ConfigureAwait(false);
            if (!response.Ok && response.Error is not ("not_found" or "not_activated"))
            {
                return LicenseOperationResult.Failure(response.Error ?? "deactivation_failed", response.Message ?? "The license could not be deactivated on the server.");
            }
            ClearLocal();
            return LicenseOperationResult.Success("This device was deactivated. You can now activate LogHunter on another device.");
        }
        catch (LicenseServerUnavailableException)
        {
            return LicenseOperationResult.Failure("offline", "The licensing server could not be reached. Deactivate again while online so the device slot is released.", offline: true);
        }
    }

    /// <summary>Removes the stored license locally (used after the server confirmed deactivation or revocation).</summary>
    public void ClearLocal()
    {
        lock (_gate)
        {
            _stored = new StoredLicense { MaxSeenUtc = DateTimeOffset.UtcNow };
            _claims = null;
            _storage.Clear();
            Recompute();
        }
    }

    private void ApplyToken(string token, string? email)
    {
        lock (_gate)
        {
            var now = _clock().ToUniversalTime();
            _stored = new StoredLicense
            {
                Token = token,
                Email = email,
                LastValidatedUtc = now,
                MaxSeenUtc = now > (_stored?.MaxSeenUtc ?? DateTimeOffset.MinValue) ? now : _stored!.MaxSeenUtc
            };
            _storage.Save(_stored);
            Recompute();
        }
    }
}
