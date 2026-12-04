using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Innovayse.Hostpanel.Shared.MultiTenancy;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Auth.Queries.ListMyExternalLogins;

/// <summary>Handles <see cref="ListMyExternalLoginsQuery"/>: the caller's links and whether the account has a password.</summary>
public sealed class ListMyExternalLoginsHandler
{
    /// <summary>The database.</summary>
    private readonly IHostpanelDbContext _db;

    /// <summary>Tells whether the account has a password.</summary>
    private readonly IExternalSignInAccounts _accounts;

    /// <summary>Resolves the usable sign-in plugins, for their names.</summary>
    private readonly ISignInPluginResolver _plugins;

    /// <summary>The caller.</summary>
    private readonly ICurrentUserService _caller;

    /// <summary>Initializes the handler.</summary>
    /// <param name="db">The database.</param>
    /// <param name="accounts">Tells whether the account has a password.</param>
    /// <param name="plugins">Resolves the usable sign-in plugins.</param>
    /// <param name="caller">The caller.</param>
    public ListMyExternalLoginsHandler(
        IHostpanelDbContext db, IExternalSignInAccounts accounts, ISignInPluginResolver plugins, ICurrentUserService caller)
    {
        _db = db;
        _accounts = accounts;
        _plugins = plugins;
        _caller = caller;
    }

    /// <summary>Lists the links.</summary>
    /// <param name="query">The query.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The links, ordered by provider key, and the password flag.</returns>
    public async Task<Result<ExternalLoginListDto>> HandleAsync(ListMyExternalLoginsQuery query, CancellationToken ct)
    {
        var userId = _caller.RequireUserId();
        var links = await _db.ExternalLogins.AsNoTracking()
            .Where(l => l.UserId == userId)
            .OrderBy(l => l.ProviderKey)
            .ToListAsync(ct);
        var names = (await _plugins.ResolveAllAsync(ct))
            .ToDictionary(p => p.ProviderKey, p => p.DisplayName, StringComparer.Ordinal);

        var logins = links
            .Select(l => new ExternalLoginDto(
                l.ProviderKey, names.GetValueOrDefault(l.ProviderKey, l.ProviderKey), l.EmailAtLink, l.CreatedAt))
            .ToList();
        return Result<ExternalLoginListDto>.Success(
            new ExternalLoginListDto(await _accounts.HasPasswordAsync(userId, ct), logins));
    }
}
