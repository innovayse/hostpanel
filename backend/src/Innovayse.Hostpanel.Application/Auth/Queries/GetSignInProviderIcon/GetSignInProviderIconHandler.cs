using Innovayse.Hostpanel.Application.Admin.Plugins.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Auth.Queries.GetSignInProviderIcon;

/// <summary>
/// Handles <see cref="GetSignInProviderIconQuery"/>: the icon of a usable sign-in plugin only, so the anonymous route
/// tells nothing about plugins that are off or not sign-in plugins.
/// </summary>
public sealed class GetSignInProviderIconHandler
{
    /// <summary>Resolves the usable sign-in plugins.</summary>
    private readonly ISignInPluginResolver _plugins;

    /// <summary>The loaded plugins' icons.</summary>
    private readonly IPluginRegistry _registry;

    /// <summary>Initializes the handler.</summary>
    /// <param name="plugins">Resolves the usable sign-in plugins.</param>
    /// <param name="registry">The loaded plugins' icons.</param>
    public GetSignInProviderIconHandler(ISignInPluginResolver plugins, IPluginRegistry registry)
    {
        _plugins = plugins;
        _registry = registry;
    }

    /// <summary>Reads the icon.</summary>
    /// <param name="query">The query.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The icon; <c>EXTERNAL_SIGN_IN_PROVIDER_NOT_FOUND</c> or <c>PLUGIN_ICON_NOT_FOUND</c>.</returns>
    public async Task<Result<PluginIconDto>> HandleAsync(GetSignInProviderIconQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var plugin = await _plugins.ResolveAsync(query.ProviderKey, ct);
        if (plugin is null)
        {
            return Result<PluginIconDto>.FailureCode(HostpanelErrorCodes.EXTERNAL_SIGN_IN_PROVIDER_NOT_FOUND);
        }

        var icon = _registry.GetIcon(plugin.PluginId);
        return icon is null
            ? Result<PluginIconDto>.FailureCode(HostpanelErrorCodes.PLUGIN_ICON_NOT_FOUND)
            : Result<PluginIconDto>.Success(icon);
    }
}
