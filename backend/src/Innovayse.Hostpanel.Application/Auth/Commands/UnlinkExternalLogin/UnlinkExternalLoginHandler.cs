using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Innovayse.Hostpanel.Shared.MultiTenancy;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Auth.Commands.UnlinkExternalLogin;

/// <summary>
/// Handles <see cref="UnlinkExternalLoginCommand"/>: removes the caller's identity of the provider, unless it is the
/// account's last way to sign in (no password and no other linked identity).
/// </summary>
public sealed class UnlinkExternalLoginHandler
{
    /// <summary>The database.</summary>
    private readonly IHostpanelDbContext _db;

    /// <summary>Tells whether the account has a password.</summary>
    private readonly IExternalSignInAccounts _accounts;

    /// <summary>The caller.</summary>
    private readonly ICurrentUserService _caller;

    /// <summary>Initializes the handler.</summary>
    /// <param name="db">The database.</param>
    /// <param name="accounts">Tells whether the account has a password.</param>
    /// <param name="caller">The caller.</param>
    public UnlinkExternalLoginHandler(IHostpanelDbContext db, IExternalSignInAccounts accounts, ICurrentUserService caller)
    {
        _db = db;
        _accounts = accounts;
        _caller = caller;
    }

    /// <summary>Unlinks the identity.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The unlinked provider; <c>EXTERNAL_LOGIN_NOT_FOUND</c> when none is linked;
    /// <c>EXTERNAL_LOGIN_LAST_METHOD_CONFLICT</c> when it is the last way to sign in.
    /// </returns>
    public async Task<Result<ExternalLoginUnlinkedDto>> HandleAsync(UnlinkExternalLoginCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var userId = _caller.RequireUserId();
        var logins = await _db.ExternalLogins.Where(l => l.UserId == userId).ToListAsync(ct);
        var login = logins.FirstOrDefault(l => string.Equals(l.ProviderKey, cmd.ProviderKey, StringComparison.Ordinal));
        if (login is null)
        {
            return Result<ExternalLoginUnlinkedDto>.FailureCode(HostpanelErrorCodes.EXTERNAL_LOGIN_NOT_FOUND);
        }

        if (logins.Count == 1 && !await _accounts.HasPasswordAsync(userId, ct))
        {
            return Result<ExternalLoginUnlinkedDto>.FailureCode(HostpanelErrorCodes.EXTERNAL_LOGIN_LAST_METHOD_CONFLICT);
        }

        _db.ExternalLogins.Remove(login);
        await _db.SaveChangesAsync(ct);
        return Result<ExternalLoginUnlinkedDto>.Success(new ExternalLoginUnlinkedDto(login.ProviderKey));
    }
}
