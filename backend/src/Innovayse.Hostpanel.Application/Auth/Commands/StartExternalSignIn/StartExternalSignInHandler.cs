using Hostpanel.Sdk.Plugins.SignIn;
using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Domain.Auth;
using Innovayse.Hostpanel.Domain.Auth.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Innovayse.Hostpanel.Shared.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Application.Auth.Commands.StartExternalSignIn;

/// <summary>
/// Handles <see cref="StartExternalSignInCommand"/>: generates the state, nonce, PKCE verifier and browser-binding secret
/// (32 random bytes each), keeps only the hashes of the state and the binding secret and the encrypted verifier, and asks
/// the plugin for the provider's authorization address.
/// </summary>
public sealed class StartExternalSignInHandler
{
    /// <summary>How long the plugin may take to build the address.</summary>
    private static readonly TimeSpan PluginTimeout = TimeSpan.FromSeconds(15);

    /// <summary>How long a used or expired attempt is kept before it is removed.</summary>
    private static readonly TimeSpan Retention = TimeSpan.FromDays(1);

    /// <summary>Resolves the usable sign-in plugins.</summary>
    private readonly ISignInPluginResolver _plugins;

    /// <summary>The database.</summary>
    private readonly IHostpanelDbContext _db;

    /// <summary>Encrypts the verifier at rest.</summary>
    private readonly ISecretSettingCipher _cipher;

    /// <summary>The caller, whose account a link attempt links to.</summary>
    private readonly ICurrentUserService _caller;

    /// <summary>The client portal's public base URL, which the callback address is built on.</summary>
    private readonly IOptions<ClientPortalOptions> _portal;

    /// <summary>The clock.</summary>
    private readonly TimeProvider _time;

    /// <summary>Logs a failing plugin by id and exception type only.</summary>
    private readonly ILogger<StartExternalSignInHandler> _logger;

    /// <summary>Initializes the handler.</summary>
    /// <param name="plugins">Resolves the usable sign-in plugins.</param>
    /// <param name="db">The database.</param>
    /// <param name="cipher">Encrypts the verifier at rest.</param>
    /// <param name="caller">The caller.</param>
    /// <param name="portal">The client portal options.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logger">Logs a failing plugin.</param>
    public StartExternalSignInHandler(
        ISignInPluginResolver plugins,
        IHostpanelDbContext db,
        ISecretSettingCipher cipher,
        ICurrentUserService caller,
        IOptions<ClientPortalOptions> portal,
        TimeProvider time,
        ILogger<StartExternalSignInHandler> logger)
    {
        _plugins = plugins;
        _db = db;
        _cipher = cipher;
        _caller = caller;
        _portal = portal;
        _time = time;
        _logger = logger;
    }

    /// <summary>Starts the attempt.</summary>
    /// <param name="cmd">The validated command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The authorization address and the binding secret; <c>EXTERNAL_SIGN_IN_PROVIDER_NOT_FOUND</c> when no usable plugin
    /// answers to the key; <c>EXTERNAL_SIGN_IN_UNAUTHORIZED</c> for a link without a signed-in caller or when the plugin
    /// fails.
    /// </returns>
    public async Task<Result<ExternalSignInStartedDto>> HandleAsync(StartExternalSignInCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        string? linkUserId = null;
        if (cmd.Purpose == ExternalSignInPurpose.Link)
        {
            linkUserId = _caller.UserId;
            if (string.IsNullOrEmpty(linkUserId))
            {
                return Result<ExternalSignInStartedDto>.FailureCode(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
            }
        }

        // The validator required the key.
        var plugin = await _plugins.ResolveAsync(cmd.ProviderKey ?? string.Empty, ct);
        if (plugin is null)
        {
            return Result<ExternalSignInStartedDto>.FailureCode(HostpanelErrorCodes.EXTERNAL_SIGN_IN_PROVIDER_NOT_FOUND);
        }

        var state = ExternalSignInSecrets.NewValue();
        var nonce = ExternalSignInSecrets.NewValue();
        var verifier = ExternalSignInSecrets.NewValue();
        var binding = ExternalSignInSecrets.NewValue();
        var redirectUri = ExternalSignInPaths.Callback(_portal.Value, plugin.ProviderKey);

        SignInChallenge challenge;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(PluginTimeout);
            challenge = await plugin.Plugin.CreateChallengeAsync(
                new SignInChallengeContext(redirectUri, state, nonce, ExternalSignInSecrets.Challenge(verifier), null),
                timeout.Token);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Sign-in plugin {PluginId} failed to build a challenge: {ExceptionType}.", plugin.PluginId, ex.GetType().Name);
            return Result<ExternalSignInStartedDto>.FailureCode(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        }

        // The browser is sent only to an absolute https address, whatever the plugin answered.
        if (challenge?.AuthorizationUrl is not { IsAbsoluteUri: true } url || url.Scheme != Uri.UriSchemeHttps)
        {
            _logger.LogWarning("Sign-in plugin {PluginId} answered an authorization address that is not absolute https.", plugin.PluginId);
            return Result<ExternalSignInStartedDto>.FailureCode(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        }

        var now = _time.GetUtcNow();

        // Used and expired attempts are kept a day for diagnosis and then removed here, so no job is needed.
        var cutoff = now - Retention;
        var expired = await _db.ExternalSignInAttempts.Where(a => a.ExpiresAt < cutoff).ToListAsync(ct);
        _db.ExternalSignInAttempts.RemoveRange(expired);

        _db.ExternalSignInAttempts.Add(ExternalSignInAttempt.Start(
            ExternalSignInSecrets.Hash(state),
            nonce,
            _cipher.Protect(verifier),
            plugin.ProviderKey,
            cmd.Purpose,
            linkUserId,
            ExternalSignInSecrets.Hash(binding),
            cmd.ReturnPath,
            now));
        await _db.SaveChangesAsync(ct);

        return Result<ExternalSignInStartedDto>.Success(new ExternalSignInStartedDto(url.AbsoluteUri, binding));
    }
}
