using System.Text.Json;
using Innovayse.Hostpanel.Shared.Settings;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Innovayse.Hostpanel.API.Auth;

/// <summary>
/// Validates an OpenID Connect Back-Channel Logout 1.0 logout token against the configured issuer and the provider's
/// published signing keys (taken from the same discovery document the sign-in uses).
/// </summary>
public sealed class OidcLogoutTokenValidator
{
    /// <summary>The event member every logout token must carry.</summary>
    private const string LogoutEvent = "http://schemas.openid.net/event/backchannel-logout";

    /// <summary>The allowed clock skew on <c>iat</c> and <c>exp</c>.</summary>
    private static readonly TimeSpan Skew = TimeSpan.FromMinutes(5);

    /// <summary>The OIDC handler options whose configuration manager supplies the signing keys.</summary>
    private readonly IOptionsMonitor<OpenIdConnectOptions> _oidc;

    /// <summary>The issuer, client id and extra audiences.</summary>
    private readonly OidcClientOptions _settings;

    /// <summary>The client id the token must be addressed to.</summary>
    private readonly string _clientId;

    /// <summary>Remembers token ids already used, so a replay inside the validity window is refused.</summary>
    private readonly IMemoryCache _seen;

    /// <summary>The clock.</summary>
    private readonly TimeProvider _clock;

    /// <summary>The logger.</summary>
    private readonly ILogger<OidcLogoutTokenValidator> _logger;

    /// <summary>The token handler.</summary>
    private readonly JsonWebTokenHandler _handler = new();

    /// <summary>Initializes a new instance of the <see cref="OidcLogoutTokenValidator"/> class.</summary>
    /// <param name="oidc">The OIDC handler options.</param>
    /// <param name="settings">The OIDC client settings.</param>
    /// <param name="sso">The authority and client id settings.</param>
    /// <param name="seen">Replay memory.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="logger">The logger.</param>
    public OidcLogoutTokenValidator(
        IOptionsMonitor<OpenIdConnectOptions> oidc,
        IOptions<OidcClientOptions> settings,
        IOptions<SsoOptions> sso,
        IMemoryCache seen,
        TimeProvider clock,
        ILogger<OidcLogoutTokenValidator> logger)
    {
        _oidc = oidc;
        _settings = settings.Value;
        _clientId = sso.Value.ClientId ?? string.Empty;
        _seen = seen;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Validates a logout token.</summary>
    /// <param name="logoutToken">The raw <c>logout_token</c> form value.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The subject and optional provider session id the token names, or null when the token is not acceptable.</returns>
    public async Task<(string Subject, string? SessionId)?> ValidateAsync(string? logoutToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(logoutToken) || string.IsNullOrWhiteSpace(_settings.BearerIssuer))
        {
            return null;
        }

        try
        {
            var options = _oidc.Get(Extensions.OidcAuthenticationRegistration.ChallengeScheme);
            var configuration = await options.ConfigurationManager!.GetConfigurationAsync(ct);
            var audiences = new List<string> { _clientId };
            audiences.AddRange(_settings.AdditionalLogoutAudiences.Where(a => !string.IsNullOrWhiteSpace(a)));

            var parameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = _settings.BearerIssuer,
                ValidateAudience = true,
                ValidAudiences = audiences,
                RequireSignedTokens = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKeys = configuration.SigningKeys.Concat(configuration.JsonWebKeySet?.GetSigningKeys() ?? []),
                ValidateLifetime = false,
                RequireExpirationTime = false,
            };

            var result = await _handler.ValidateTokenAsync(logoutToken, parameters);
            if (!result.IsValid || result.SecurityToken is not JsonWebToken token)
            {
                _logger.LogWarning("Back-channel logout refused: {Reason}", result.Exception?.GetType().Name ?? "invalid token");
                return null;
            }

            return Accept(token) ? (token.Subject, SessionIdOf(token)) : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Keys unreachable or a malformed token: not verified, so not admitted.
            _logger.LogWarning("Back-channel logout refused: {Reason}", ex.GetType().Name);
            return null;
        }
    }

    /// <summary>Checks the claims a logout token must and must not carry (spec section 2.4 and 2.6), then claims its id once.</summary>
    /// <param name="token">The signature-checked token.</param>
    /// <returns>True when the token is acceptable and was not used before.</returns>
    private bool Accept(JsonWebToken token)
    {
        if (string.IsNullOrEmpty(token.Subject) && SessionIdOf(token) is null)
        {
            return false;
        }

        if (string.IsNullOrEmpty(token.Id) || token.TryGetClaim("nonce", out _))
        {
            return false;
        }

        if (!token.TryGetPayloadValue<JsonElement>("events", out var events)
            || events.ValueKind != JsonValueKind.Object
            || !events.TryGetProperty(LogoutEvent, out _)
            || !token.TryGetPayloadValue<long>("iat", out var iat)
            || !token.TryGetPayloadValue<long>("exp", out var exp))
        {
            return false;
        }

        var now = _clock.GetUtcNow();
        if (now > DateTimeOffset.FromUnixTimeSeconds(exp) + Skew
            || (now - DateTimeOffset.FromUnixTimeSeconds(iat)).Duration() > Skew)
        {
            return false;
        }

        if (_seen.TryGetValue("oidc-logout:" + token.Id, out _))
        {
            _logger.LogWarning("Back-channel logout refused: the token was already used.");
            return false;
        }

        _seen.Set("oidc-logout:" + token.Id, true, Skew + Skew);
        return true;
    }

    /// <summary>Reads the optional provider session id.</summary>
    /// <param name="token">The token.</param>
    /// <returns>The <c>sid</c>, or null when absent or blank.</returns>
    private static string? SessionIdOf(JsonWebToken token)
    {
        return token.TryGetPayloadValue<string>("sid", out var sid) && !string.IsNullOrWhiteSpace(sid) ? sid : null;
    }
}
