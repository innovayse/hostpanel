using Innovayse.Hostpanel.Domain.Auth.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Auth;

/// <summary>
/// One pending external sign-in: what the host generated when the browser was sent to the provider, kept until the
/// provider sends it back. The raw <c>state</c> and the browser-binding secret are never stored, only their SHA-256
/// hashes; the PKCE verifier is stored encrypted. An attempt is used once: it is consumed by a concurrency-checked save before
/// the plugin is called, and an expired one is never accepted.
/// </summary>
public sealed class ExternalSignInAttempt : BaseEntity, IAggregateRoot
{
    /// <summary>How long an attempt waits for the provider's answer.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    /// <summary>The length of a hex SHA-256 hash.</summary>
    public const int HashLength = 64;

    /// <summary>The longest stored nonce (base64url of 32 bytes is 43 characters).</summary>
    public const int MaxNonceLength = 64;

    /// <summary>The longest stored, encrypted verifier.</summary>
    public const int MaxProtectedVerifierLength = 1024;

    /// <summary>The longest return path.</summary>
    public const int MaxReturnPathLength = 512;

    /// <summary>Gets the hex SHA-256 hash of the <c>state</c> sent to the provider.</summary>
    public string StateHash { get; private set; } = string.Empty;

    /// <summary>Gets the nonce sent to the provider.</summary>
    public string Nonce { get; private set; } = string.Empty;

    /// <summary>Gets the PKCE verifier, encrypted with the host's secret cipher.</summary>
    public string ProtectedCodeVerifier { get; private set; } = string.Empty;

    /// <summary>Gets the provider key of the sign-in plugin the attempt runs against.</summary>
    public string ProviderKey { get; private set; } = string.Empty;

    /// <summary>Gets what the attempt was started for.</summary>
    public ExternalSignInPurpose Purpose { get; private set; }

    /// <summary>Gets the account a <see cref="ExternalSignInPurpose.Link"/> attempt links to; <see langword="null"/> for a sign-in.</summary>
    public string? LinkUserId { get; private set; }

    /// <summary>Gets the hex SHA-256 hash of the secret held in the starting browser's binding cookie.</summary>
    public string BindingHash { get; private set; } = string.Empty;

    /// <summary>Gets the local path the browser returns to after the attempt, or <see langword="null"/> for the default.</summary>
    public string? ReturnPath { get; private set; }

    /// <summary>Gets when the attempt was started.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Gets when the attempt stops being accepted.</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Gets when the attempt was used, or <see langword="null"/> while it is pending.</summary>
    public DateTimeOffset? ConsumedAt { get; private set; }

    /// <summary>EF Core materialisation only.</summary>
    private ExternalSignInAttempt()
    {
    }

    /// <summary>Starts an attempt.</summary>
    /// <param name="stateHash">The hex SHA-256 hash of the state.</param>
    /// <param name="nonce">The nonce.</param>
    /// <param name="protectedCodeVerifier">The encrypted PKCE verifier.</param>
    /// <param name="providerKey">The provider key.</param>
    /// <param name="purpose">What the attempt is for.</param>
    /// <param name="linkUserId">The account to link to; required for <see cref="ExternalSignInPurpose.Link"/>, ignored otherwise.</param>
    /// <param name="bindingHash">The hex SHA-256 hash of the browser-binding secret.</param>
    /// <param name="returnPath">An already validated local return path, or <see langword="null"/>.</param>
    /// <param name="now">The moment the attempt starts.</param>
    /// <returns>The new, unsaved attempt.</returns>
    public static ExternalSignInAttempt Start(
        string stateHash,
        string nonce,
        string protectedCodeVerifier,
        string providerKey,
        ExternalSignInPurpose purpose,
        string? linkUserId,
        string bindingHash,
        string? returnPath,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateHash);
        ArgumentException.ThrowIfNullOrWhiteSpace(nonce);
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedCodeVerifier);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(bindingHash);
        if (purpose == ExternalSignInPurpose.Link)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(linkUserId);
        }

        return new ExternalSignInAttempt
        {
            StateHash = stateHash,
            Nonce = nonce,
            ProtectedCodeVerifier = protectedCodeVerifier,
            ProviderKey = providerKey,
            Purpose = purpose,
            LinkUserId = purpose == ExternalSignInPurpose.Link ? linkUserId : null,
            BindingHash = bindingHash,
            ReturnPath = returnPath,
            CreatedAt = now,
            ExpiresAt = now + Lifetime,
        };
    }

    /// <summary>Marks the attempt used; the save that persists it fails with a concurrency conflict when another callback consumed it first.</summary>
    /// <param name="now">The moment.</param>
    /// <returns><see langword="true"/> when the attempt was pending and unexpired, so now consumed; otherwise <see langword="false"/>.</returns>
    public bool TryConsume(DateTimeOffset now)
    {
        if (ConsumedAt is not null || ExpiresAt <= now)
        {
            return false;
        }

        ConsumedAt = now;
        return true;
    }

    /// <summary>
    /// Tells whether a return path is one the host may send the browser to: a local, absolute path, never a scheme, a
    /// protocol-relative address, a backslash or a control character.
    /// </summary>
    /// <param name="path">The path the caller asked for.</param>
    /// <returns><see langword="true"/> when the path is safe to redirect to.</returns>
    public static bool IsLocalReturnPath(string? path)
    {
        if (string.IsNullOrEmpty(path) || path.Length > MaxReturnPathLength || path[0] != '/')
        {
            return false;
        }

        if (path.Length > 1 && (path[1] == '/' || path[1] == '\\'))
        {
            return false;
        }

        foreach (var c in path)
        {
            if (c == '\\' || char.IsControl(c))
            {
                return false;
            }
        }

        return true;
    }
}
