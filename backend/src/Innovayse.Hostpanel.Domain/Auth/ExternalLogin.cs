using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Auth;

/// <summary>
/// An external identity linked to a local account: the person the sign-in plugin of <see cref="ProviderKey"/> knows as
/// <see cref="Subject"/> signs in as <see cref="UserId"/>. One subject of a provider belongs to one account, and an account
/// links at most one identity of each provider; both are unique indexes.
/// </summary>
public sealed class ExternalLogin : BaseEntity, IAggregateRoot
{
    /// <summary>The longest provider key, as the SDK's <c>SignInLimits.MaxProviderKeyLength</c>.</summary>
    public const int MaxProviderKeyLength = 32;

    /// <summary>The longest subject, as the SDK's <c>SignInLimits.MaxSubjectLength</c>.</summary>
    public const int MaxSubjectLength = 255;

    /// <summary>The longest email, as the SDK's <c>SignInLimits.MaxEmailLength</c>.</summary>
    public const int MaxEmailLength = 254;

    /// <summary>The longest local user id (the Identity key column length).</summary>
    public const int MaxUserIdLength = 450;

    /// <summary>Gets the local account the identity signs in as.</summary>
    public string UserId { get; private set; } = string.Empty;

    /// <summary>Gets the sign-in plugin's provider key.</summary>
    public string ProviderKey { get; private set; } = string.Empty;

    /// <summary>Gets the provider's stable id of the person.</summary>
    public string Subject { get; private set; } = string.Empty;

    /// <summary>Gets the email the provider gave when the identity was linked, or <see langword="null"/> when it gave none.</summary>
    public string? EmailAtLink { get; private set; }

    /// <summary>Gets when the identity was linked.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>EF Core materialisation only.</summary>
    private ExternalLogin()
    {
    }

    /// <summary>Links an external identity to a local account.</summary>
    /// <param name="userId">The local account.</param>
    /// <param name="providerKey">The sign-in plugin's provider key.</param>
    /// <param name="subject">The provider's stable id of the person.</param>
    /// <param name="email">The email the provider gave, or <see langword="null"/>; longer than the column is dropped.</param>
    /// <param name="now">The moment of the link.</param>
    /// <returns>The new, unsaved link.</returns>
    public static ExternalLogin Link(string userId, string providerKey, string subject, string? email, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        if (providerKey.Length > MaxProviderKeyLength || subject.Length > MaxSubjectLength)
        {
            throw new ArgumentException("The provider key or subject is longer than the host stores.", nameof(subject));
        }

        return new ExternalLogin
        {
            UserId = userId,
            ProviderKey = providerKey,
            Subject = subject,
            EmailAtLink = email is { Length: <= MaxEmailLength } ? email : null,
            CreatedAt = now,
        };
    }
}
