using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Infrastructure.Plugins.Extensions;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Infrastructure.Plugins;

/// <summary>
/// Reads the modules of a server group's servers and asks the manifest of the plugin that serves each whether it declares
/// <see cref="PluginCapabilities.ProvisioningPanelReseller"/>. Only manifests are read; no plugin is activated or called.
/// </summary>
public sealed class ProductResellerSupport : IProductResellerSupport
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Finds the plugin that serves a server module.</summary>
    private readonly IServerModulePluginResolver _resolver;

    /// <summary>Registry of plugins loaded at startup.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>Initializes a new instance of the <see cref="ProductResellerSupport"/> class.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="resolver">Finds the plugin that serves a server module.</param>
    /// <param name="registry">Registry of plugins loaded at startup.</param>
    public ProductResellerSupport(IHostpanelDbContext context, IServerModulePluginResolver resolver, PluginRegistry registry)
    {
        _context = context;
        _resolver = resolver;
        _registry = registry;
    }

    /// <inheritdoc/>
    public async Task<bool> SupportsAsync(int? serverGroupId, CancellationToken ct)
    {
        if (serverGroupId is not { } groupId)
        {
            return false;
        }

        var modules = await _context.Servers.AsNoTracking()
            .Where(s => s.ServerGroupId == groupId)
            .Select(s => s.Module)
            .Distinct()
            .ToListAsync(ct);

        return modules.Count > 0 && modules.All(Declares);
    }

    /// <summary>Tells whether exactly one plugin serves the module as a panel and that plugin declares reseller support.</summary>
    /// <param name="module">The server's module id.</param>
    /// <returns><see langword="true"/> when the serving plugin declares <c>provisioningPanelReseller</c>.</returns>
    private bool Declares(string module)
    {
        var match = _resolver.Find(module, PluginCapabilities.ProvisioningPanel);
        return match.Outcome is ServerModulePluginOutcome.Served
            && _registry.Find(match.PluginId!)?.Manifest.Declares(PluginCapabilities.ProvisioningPanelReseller) == true;
    }
}
