using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Auth.Queries.ListSignInProviders;

/// <summary>Handles <see cref="ListSignInProvidersQuery"/>: the usable sign-in plugins by key, name and icon address.</summary>
public sealed class ListSignInProvidersHandler
{
    /// <summary>Resolves the usable sign-in plugins.</summary>
    private readonly ISignInPluginResolver _plugins;

    /// <summary>Initializes the handler.</summary>
    /// <param name="plugins">Resolves the usable sign-in plugins.</param>
    public ListSignInProvidersHandler(ISignInPluginResolver plugins)
    {
        _plugins = plugins;
    }

    /// <summary>Lists the providers.</summary>
    /// <param name="query">The query.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The providers, ordered by key; empty when none is usable.</returns>
    public async Task<Result<IReadOnlyList<SignInProviderDto>>> HandleAsync(ListSignInProvidersQuery query, CancellationToken ct)
    {
        var plugins = await _plugins.ResolveAllAsync(ct);
        IReadOnlyList<SignInProviderDto> providers = plugins
            .Select(p => new SignInProviderDto(
                p.ProviderKey,
                p.DisplayName,
                p.HasIcon ? $"/api/auth/external/{p.ProviderKey}/icon" : null))
            .ToList();
        return Result<IReadOnlyList<SignInProviderDto>>.Success(providers);
    }
}
