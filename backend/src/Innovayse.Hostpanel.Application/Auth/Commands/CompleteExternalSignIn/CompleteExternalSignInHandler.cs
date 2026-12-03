using Hostpanel.Sdk.Plugins.SignIn;
using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Auth.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Limits;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Application.Fraud.Commands.RecordFraudDecision;
using Innovayse.Hostpanel.Application.Fraud.Extensions;
using Innovayse.Hostpanel.Application.IntegrationEvents.Contracts;
using Innovayse.Hostpanel.Domain.Auth;
using Innovayse.Hostpanel.Domain.Auth.Enums;
using Innovayse.Hostpanel.Domain.Fraud.Enums;
using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Innovayse.Hostpanel.Shared.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Auth.Commands.CompleteExternalSignIn;

/// <summary>
/// Handles <see cref="CompleteExternalSignInCommand"/>: matches the state by its hash, checks the binding secret in
/// constant time, the expiry and the single use, consumes the attempt with a conditional update, and only then lets the
/// plugin exchange the code. The verified identity then maps to an account by the host's rules alone:
/// <list type="number">
/// <item>an identity already linked signs in as its account (a second factor still applies);</item>
/// <item>a link attempt links it to the account that started it, unless it belongs to another account;</item>
/// <item>with the operator's switch on, a provider-verified email that matches an account links to it and signs in;</item>
/// <item>with the operator's other switch on, a provider-verified email that matches no account registers one;</item>
/// <item>anything else is refused: an unverified email never reaches an existing account.</item>
/// </list>
/// Every refusal keeps the caller signed out; nothing from the provider is logged.
/// </summary>
public sealed class CompleteExternalSignInHandler
{
    /// <summary>How long the plugin may take to exchange the code.</summary>
    private static readonly TimeSpan PluginTimeout = TimeSpan.FromSeconds(20);

    /// <summary>Resolves the usable sign-in plugins.</summary>
    private readonly ISignInPluginResolver _plugins;

    /// <summary>The database.</summary>
    private readonly IHostpanelDbContext _db;

    /// <summary>Reveals the stored verifier.</summary>
    private readonly ISecretSettingCipher _cipher;

    /// <summary>The local accounts.</summary>
    private readonly IUserService _users;

    /// <summary>Account reads and the passwordless create external sign-in needs.</summary>
    private readonly IExternalSignInAccounts _accounts;

    /// <summary>Issues the pending token for accounts with a second factor.</summary>
    private readonly ITwoFactorChallengeService _challenges;

    /// <summary>Signs the access token.</summary>
    private readonly IJwtService _tokens;

    /// <summary>The bus a registration publishes its event on and asks the fraud check through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>The instance's client cap, which a registration must respect.</summary>
    private readonly InstanceLimitGuard _limits;

    /// <summary>The caller, for the fraud log's address.</summary>
    private readonly ICurrentUserService _caller;

    /// <summary>The client portal options, which the callback address is built on.</summary>
    private readonly IOptions<ClientPortalOptions> _portal;

    /// <summary>The clock.</summary>
    private readonly TimeProvider _time;

    /// <summary>Logs failures by plugin id and exception type only.</summary>
    private readonly ILogger<CompleteExternalSignInHandler> _logger;

    /// <summary>Initializes the handler.</summary>
    /// <param name="plugins">Resolves the usable sign-in plugins.</param>
    /// <param name="db">The database.</param>
    /// <param name="cipher">Reveals the stored verifier.</param>
    /// <param name="users">The local accounts.</param>
    /// <param name="accounts">Account reads and the passwordless create.</param>
    /// <param name="challenges">Issues the pending token for accounts with a second factor.</param>
    /// <param name="tokens">Signs the access token.</param>
    /// <param name="bus">The message bus.</param>
    /// <param name="limits">The instance's client cap.</param>
    /// <param name="caller">The caller.</param>
    /// <param name="portal">The client portal options.</param>
    /// <param name="time">The clock.</param>
    /// <param name="logger">Logs failures.</param>
    public CompleteExternalSignInHandler(
        ISignInPluginResolver plugins,
        IHostpanelDbContext db,
        ISecretSettingCipher cipher,
        IUserService users,
        IExternalSignInAccounts accounts,
        ITwoFactorChallengeService challenges,
        IJwtService tokens,
        IMessageBus bus,
        InstanceLimitGuard limits,
        ICurrentUserService caller,
        IOptions<ClientPortalOptions> portal,
        TimeProvider time,
        ILogger<CompleteExternalSignInHandler> logger)
    {
        _plugins = plugins;
        _db = db;
        _cipher = cipher;
        _users = users;
        _accounts = accounts;
        _challenges = challenges;
        _tokens = tokens;
        _bus = bus;
        _limits = limits;
        _caller = caller;
        _portal = portal;
        _time = time;
        _logger = logger;
    }

    /// <summary>Completes the attempt.</summary>
    /// <param name="cmd">The relayed callback.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The session, the second-factor pending token or the link; <c>EXTERNAL_SIGN_IN_UNAUTHORIZED</c> for an unknown,
    /// expired, used or foreign attempt or an identity the provider did not confirm;
    /// <c>EXTERNAL_SIGN_IN_PROVIDER_NOT_FOUND</c> when the plugin is no longer usable; <c>EXTERNAL_LOGIN_ALREADY_LINKED</c>
    /// for an identity of another account; <c>EXTERNAL_SIGN_IN_ACCOUNT_NOT_FOUND</c> when no rule maps the identity;
    /// <c>EXTERNAL_SIGN_IN_REGISTRATION_FAILED</c> or <c>INSTANCE_CLIENT_LIMIT_REACHED</c> when a registration is refused.
    /// </returns>
    public async Task<Result<ExternalSignInCompletedDto>> HandleAsync(CompleteExternalSignInCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var parameters = cmd.Parameters ?? new Dictionary<string, string>();
        if (string.IsNullOrEmpty(cmd.ProviderKey)
            || string.IsNullOrEmpty(cmd.BindingToken)
            || !parameters.TryGetValue("state", out var state)
            || string.IsNullOrEmpty(state))
        {
            return Refused(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        }

        var now = _time.GetUtcNow();
        var stateHash = ExternalSignInSecrets.Hash(state);
        var attempt = await _db.ExternalSignInAttempts.AsNoTracking()
            .FirstOrDefaultAsync(a => a.StateHash == stateHash, ct);
        if (attempt is null
            || !string.Equals(attempt.ProviderKey, cmd.ProviderKey, StringComparison.Ordinal)
            || !ExternalSignInSecrets.HashesEqual(attempt.BindingHash, ExternalSignInSecrets.Hash(cmd.BindingToken))
            || attempt.ConsumedAt is not null
            || attempt.ExpiresAt <= now)
        {
            return Refused(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        }

        // Single use: the conditional update is the one place that decides which callback owns the attempt, before any
        // plugin call, so a replayed or raced state is refused even while the first is still running.
        var id = attempt.Id;
        var consumed = await _db.ExternalSignInAttempts
            .Where(a => a.Id == id && a.ConsumedAt == null && a.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.ConsumedAt, now), ct);
        if (consumed != 1)
        {
            return Refused(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        }

        if (parameters.ContainsKey("error") || !parameters.TryGetValue("code", out var code) || string.IsNullOrEmpty(code))
        {
            return Refused(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        }

        var plugin = await _plugins.ResolveAsync(attempt.ProviderKey, ct);
        if (plugin is null)
        {
            return Refused(HostpanelErrorCodes.EXTERNAL_SIGN_IN_PROVIDER_NOT_FOUND);
        }

        var identity = await VerifyAsync(plugin, attempt, code, parameters, ct);
        if (identity is null)
        {
            return Refused(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        }

        var existing = await _db.ExternalLogins.AsNoTracking()
            .FirstOrDefaultAsync(l => l.ProviderKey == attempt.ProviderKey && l.Subject == identity.Subject, ct);

        if (attempt.Purpose == ExternalSignInPurpose.Link)
        {
            return await LinkAsync(attempt, identity, existing, now, ct);
        }

        if (existing is not null)
        {
            return await SignInAsync(existing.UserId, attempt, ct);
        }

        return await MapByEmailAsync(attempt, identity, now, ct);
    }

    /// <summary>A refusal with no data.</summary>
    /// <param name="code">The error code.</param>
    /// <returns>The failed result.</returns>
    private static Result<ExternalSignInCompletedDto> Refused(string code)
    {
        return Result<ExternalSignInCompletedDto>.FailureCode(code);
    }

    /// <summary>Trims a provider name to the stored length.</summary>
    /// <param name="name">The name, or <see langword="null"/>.</param>
    /// <returns>The trimmed name, or <see langword="null"/>.</returns>
    private static string? Name(string? name)
    {
        return name is { Length: > SignInLimits.MaxNameLength } ? name[..SignInLimits.MaxNameLength] : name;
    }

    /// <summary>Lets the plugin exchange the code and verify the answer.</summary>
    /// <param name="plugin">The plugin.</param>
    /// <param name="attempt">The consumed attempt.</param>
    /// <param name="code">The authorization code.</param>
    /// <param name="parameters">Every callback value.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The verified identity with a usable subject, or <see langword="null"/>.</returns>
    private async Task<ExternalIdentity?> VerifyAsync(
        ActiveSignInPlugin plugin,
        ExternalSignInAttempt attempt,
        string code,
        IReadOnlyDictionary<string, string> parameters,
        CancellationToken ct)
    {
        var extra = parameters
            .Where(p => p.Key is not "code" and not "state")
            .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        SignInResult result;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(PluginTimeout);
            result = await plugin.Plugin.CompleteAsync(
                new SignInCallbackContext(
                    ExternalSignInPaths.Callback(_portal.Value, attempt.ProviderKey),
                    code,
                    _cipher.Reveal(attempt.ProtectedCodeVerifier),
                    attempt.Nonce,
                    extra),
                timeout.Token);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("Sign-in plugin {PluginId} failed to complete a sign-in: {ExceptionType}.", plugin.PluginId, ex.GetType().Name);
            return null;
        }

        if (result?.Identity is not { } identity)
        {
            _logger.LogInformation("Sign-in plugin {PluginId} refused a sign-in: {Reason}.", plugin.PluginId, result?.Failure);
            return null;
        }

        if (string.IsNullOrWhiteSpace(identity.Subject) || identity.Subject.Length > SignInLimits.MaxSubjectLength)
        {
            _logger.LogWarning("Sign-in plugin {PluginId} answered a subject the host does not store.", plugin.PluginId);
            return null;
        }

        return identity;
    }

    /// <summary>Links the identity to the account that started the attempt.</summary>
    /// <param name="attempt">The consumed link attempt.</param>
    /// <param name="identity">The verified identity.</param>
    /// <param name="existing">The link the identity already has, or <see langword="null"/>.</param>
    /// <param name="now">The moment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The link, or the refusal.</returns>
    private async Task<Result<ExternalSignInCompletedDto>> LinkAsync(
        ExternalSignInAttempt attempt, ExternalIdentity identity, ExternalLogin? existing, DateTimeOffset now, CancellationToken ct)
    {
        // A link attempt always names its account (the entity requires it).
        var userId = attempt.LinkUserId ?? string.Empty;
        if (existing is not null)
        {
            return string.Equals(existing.UserId, userId, StringComparison.Ordinal)
                ? Linked(attempt)
                : Refused(HostpanelErrorCodes.EXTERNAL_LOGIN_ALREADY_LINKED);
        }

        return await TryLinkAsync(userId, attempt.ProviderKey, identity, now, ct)
            ? Linked(attempt)
            : Refused(HostpanelErrorCodes.EXTERNAL_LOGIN_ALREADY_LINKED);
    }

    /// <summary>The successful end of a link.</summary>
    /// <param name="attempt">The attempt.</param>
    /// <returns>The result.</returns>
    private static Result<ExternalSignInCompletedDto> Linked(ExternalSignInAttempt attempt)
    {
        return Result<ExternalSignInCompletedDto>.Success(new ExternalSignInCompletedDto(
            ExternalSignInOutcome.Linked, attempt.ProviderKey, attempt.ReturnPath, null, null, null));
    }

    /// <summary>Saves a new link unless the account already has one for the provider or another account won the race.</summary>
    /// <param name="userId">The account.</param>
    /// <param name="providerKey">The provider key.</param>
    /// <param name="identity">The verified identity.</param>
    /// <param name="now">The moment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the link was saved.</returns>
    private async Task<bool> TryLinkAsync(
        string userId, string providerKey, ExternalIdentity identity, DateTimeOffset now, CancellationToken ct)
    {
        if (await _db.ExternalLogins.AnyAsync(l => l.UserId == userId && l.ProviderKey == providerKey, ct))
        {
            return false;
        }

        var link = ExternalLogin.Link(userId, providerKey, identity.Subject, identity.Email, now);
        _db.ExternalLogins.Add(link);
        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (ConcurrencyConflictException)
        {
            // One of the two unique indexes refused it: the identity or the provider slot was taken meanwhile.
            _db.ExternalLogins.Remove(link);
            return false;
        }
    }

    /// <summary>Maps an identity no account has linked by its provider-verified email, as the operator allows.</summary>
    /// <param name="attempt">The consumed sign-in attempt.</param>
    /// <param name="identity">The verified identity.</param>
    /// <param name="now">The moment.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The session, or the refusal.</returns>
    private async Task<Result<ExternalSignInCompletedDto>> MapByEmailAsync(
        ExternalSignInAttempt attempt, ExternalIdentity identity, DateTimeOffset now, CancellationToken ct)
    {
        // Never by an email the provider did not verify, whatever the settings say.
        if (!identity.EmailVerified || string.IsNullOrWhiteSpace(identity.Email)
            || identity.Email.Length > SignInLimits.MaxEmailLength)
        {
            return Refused(HostpanelErrorCodes.EXTERNAL_SIGN_IN_ACCOUNT_NOT_FOUND);
        }

        var keys = new[] { SignInSettingKeys.AllowEmailLink, SignInSettingKeys.AllowRegistration };
        var settings = await _db.Settings.AsNoTracking()
            .Where(s => keys.Contains(s.Key))
            .ToDictionaryAsync(s => s.Key, s => s.Value, ct);
        var allowEmailLink = SignInSettingKeys.IsOn(settings.GetValueOrDefault(SignInSettingKeys.AllowEmailLink));
        var allowRegistration = SignInSettingKeys.IsOn(settings.GetValueOrDefault(SignInSettingKeys.AllowRegistration));

        var local = await _accounts.FindByEmailAsync(identity.Email, ct);
        if (local is not null)
        {
            if (!allowEmailLink)
            {
                return Refused(HostpanelErrorCodes.EXTERNAL_SIGN_IN_ACCOUNT_NOT_FOUND);
            }

            return await TryLinkAsync(local.Id, attempt.ProviderKey, identity, now, ct)
                ? await SignInAsync(local.Id, attempt, ct)
                : Refused(HostpanelErrorCodes.EXTERNAL_LOGIN_ALREADY_LINKED);
        }

        if (!allowRegistration)
        {
            return Refused(HostpanelErrorCodes.EXTERNAL_SIGN_IN_ACCOUNT_NOT_FOUND);
        }

        var registered = await RegisterAsync(identity, identity.Email, ct);
        if (registered.IsFailure || registered.Value is not { } userId)
        {
            return Refused(registered.ErrorCode ?? HostpanelErrorCodes.EXTERNAL_SIGN_IN_REGISTRATION_FAILED);
        }

        return await TryLinkAsync(userId, attempt.ProviderKey, identity, now, ct)
            ? await SignInAsync(userId, attempt, ct)
            : Refused(HostpanelErrorCodes.EXTERNAL_LOGIN_ALREADY_LINKED);
    }

    /// <summary>
    /// Registers an account the way <c>RegisterHandler</c> does: the fraud check, the client cap, the account with the
    /// client role and the event that creates its client row. The account has no password and a confirmed email.
    /// </summary>
    /// <param name="identity">The verified identity.</param>
    /// <param name="email">The provider-verified email.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The new account's id, or the refusal.</returns>
    private async Task<Result<string>> RegisterAsync(ExternalIdentity identity, string email, CancellationToken ct)
    {
        var verdict = await _bus.EvaluateFraudAsync(FraudCheckKind.Registration, email, null, ct);
        if (verdict.Checked)
        {
            await _bus.RecordFraudDecisionAsync(
                _logger,
                new RecordFraudDecisionCommand(
                    FraudCheckKind.Registration, verdict.Decision, null, null, _caller.IpAddress, email, verdict.Score, verdict.Reasons),
                ct);
        }

        if (verdict.Decision is FraudDecision.Rejected)
        {
            return Result<string>.FailureCode(HostpanelErrorCodes.REGISTRATION_FRAUD_REJECTED);
        }

        if (await _limits.IsClientLimitReachedAsync(ct))
        {
            return Result<string>.FailureCode(HostpanelErrorCodes.INSTANCE_CLIENT_LIMIT_REACHED);
        }

        var firstName = Name(identity.GivenName);
        var lastName = Name(identity.FamilyName);
        try
        {
            var userId = await _accounts.CreateWithVerifiedEmailAsync(email, firstName, lastName, ct);
            await _users.AddToRoleAsync(userId, Roles.Client, ct);
            await _bus.PublishAsync(new ClientRegisteredIntegrationEvent(userId, email, firstName ?? string.Empty, lastName ?? string.Empty));
            return Result<string>.Success(userId);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            _logger.LogWarning("An account could not be registered through external sign-in: {ExceptionType}.", ex.GetType().Name);
            return Result<string>.FailureCode(HostpanelErrorCodes.EXTERNAL_SIGN_IN_REGISTRATION_FAILED);
        }
    }

    /// <summary>Signs the account in the way the password sign-in does, second factor included.</summary>
    /// <param name="userId">The account.</param>
    /// <param name="attempt">The consumed attempt.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The session or the pending token; <c>EXTERNAL_SIGN_IN_UNAUTHORIZED</c> for a deleted account.</returns>
    private async Task<Result<ExternalSignInCompletedDto>> SignInAsync(string userId, ExternalSignInAttempt attempt, CancellationToken ct)
    {
        var user = await _users.FindByIdAsync(userId, ct);
        if (user is null)
        {
            return Refused(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        }

        if (await _users.IsTwoFactorEnabledAsync(user.Id, ct))
        {
            var pending = new TwoFactorPendingDto(true, _challenges.Issue(user.Id));
            return Result<ExternalSignInCompletedDto>.Success(new ExternalSignInCompletedDto(
                ExternalSignInOutcome.TwoFactorRequired, attempt.ProviderKey, attempt.ReturnPath, null, null, pending.PendingToken));
        }

        var issued = await SessionIssuer.IssueAsync(_users, _tokens, user, ct);
        if (issued.IsFailure || issued.Value is not SessionIssuedDto session)
        {
            return Refused(HostpanelErrorCodes.EXTERNAL_SIGN_IN_UNAUTHORIZED);
        }

        return Result<ExternalSignInCompletedDto>.Success(new ExternalSignInCompletedDto(
            ExternalSignInOutcome.SignedIn, attempt.ProviderKey, attempt.ReturnPath, session.AccessToken, session.ExpiresIn, null));
    }
}
