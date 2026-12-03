using Innovayse.Hostpanel.Application.Auth.Common;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// The account reads and the one write external sign-in needs beyond <see cref="IUserService"/>. Identity-backed in local
/// mode; in single sign-on mode a stand-in that holds no accounts, since the external sign-in routes answer 404 there.
/// </summary>
public interface IExternalSignInAccounts
{
    /// <summary>Finds a live account by email.</summary>
    /// <param name="email">The email.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account, or <see langword="null"/> when none (or only a deleted one) has the email.</returns>
    public Task<UserIdentity?> FindByEmailAsync(string email, CancellationToken ct);

    /// <summary>Tells whether an account has a password, that is, can sign in without an external identity.</summary>
    /// <param name="userId">The account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when a password is set.</returns>
    public Task<bool> HasPasswordAsync(string userId, CancellationToken ct);

    /// <summary>
    /// Creates an account without a password whose email is already confirmed, because the provider verified it.
    /// </summary>
    /// <param name="email">The provider-verified email.</param>
    /// <param name="firstName">Given name, or <see langword="null"/>.</param>
    /// <param name="lastName">Family name, or <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The new account's id.</returns>
    public Task<string> CreateWithVerifiedEmailAsync(string email, string? firstName, string? lastName, CancellationToken ct);
}
