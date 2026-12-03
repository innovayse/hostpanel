using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Infrastructure.Auth;

/// <summary>
/// The single sign-on mode stand-in for <see cref="IExternalSignInAccounts"/>: the external sign-in routes answer 404 in
/// that mode (<c>LocalModeOnlyFilter</c>), so this only lets their handlers be built. It holds no accounts and refuses the
/// write.
/// </summary>
public sealed class SsoExternalSignInAccounts : IExternalSignInAccounts
{
    /// <inheritdoc/>
    public Task<UserIdentity?> FindByEmailAsync(string email, CancellationToken ct) => Task.FromResult<UserIdentity?>(null);

    /// <inheritdoc/>
    public Task<bool> HasPasswordAsync(string userId, CancellationToken ct) => Task.FromResult(false);

    /// <inheritdoc/>
    public Task<string> CreateWithVerifiedEmailAsync(string email, string? firstName, string? lastName, CancellationToken ct) =>
        throw SsoModeRefusal.LocalAccountsOnly(nameof(CreateWithVerifiedEmailAsync));
}
