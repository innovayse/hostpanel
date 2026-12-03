using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Innovayse.Hostpanel.Infrastructure.Auth;

/// <summary>Implements <see cref="IExternalSignInAccounts"/> with ASP.NET Core Identity's <see cref="UserManager{TUser}"/>.</summary>
public sealed class ExternalSignInAccounts : IExternalSignInAccounts
{
    /// <summary>The Identity user manager for <see cref="AppUser"/>.</summary>
    private readonly UserManager<AppUser> _userManager;

    /// <summary>Initializes a new instance of the <see cref="ExternalSignInAccounts"/> class.</summary>
    /// <param name="userManager">The Identity user manager for <see cref="AppUser"/>.</param>
    public ExternalSignInAccounts(UserManager<AppUser> userManager)
    {
        _userManager = userManager;
    }

    /// <inheritdoc/>
    public async Task<UserIdentity?> FindByEmailAsync(string email, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        var user = await _userManager.FindByEmailAsync(email);
        if (user is null || user.IsDeleted || user.Email is not { } stored)
        {
            return null;
        }

        return new UserIdentity(user.Id, stored);
    }

    /// <inheritdoc/>
    public async Task<bool> HasPasswordAsync(string userId, CancellationToken ct)
    {
        var user = await _userManager.FindByIdAsync(userId);
        return user is not null && await _userManager.HasPasswordAsync(user);
    }

    /// <inheritdoc/>
    public async Task<string> CreateWithVerifiedEmailAsync(
        VerifiedAccountInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Email);

        var user = new AppUser
        {
            UserName = input.Email,
            Email = input.Email,

            // The provider asserted the email is verified; that assertion is the only reason this account may exist.
            EmailConfirmed = true,
            FirstName = input.FirstName ?? string.Empty,
            LastName = input.LastName ?? string.Empty,
        };

        var result = await _userManager.CreateAsync(user);
        if (!result.Succeeded)
        {
            // Identity's codes only, never the email.
            var errors = string.Join(", ", result.Errors.Select(e => e.Code));
            throw new InvalidOperationException($"External registration failed: {errors}");
        }

        return user.Id;
    }
}
