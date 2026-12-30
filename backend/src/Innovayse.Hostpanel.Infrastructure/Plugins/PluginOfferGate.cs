using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Infrastructure.Plugins.Enums;
using Innovayse.Hostpanel.Infrastructure.Plugins.Extensions;

namespace Innovayse.Hostpanel.Infrastructure.Plugins;

/// <summary>Answers <see cref="IPluginOfferGate"/> from the loaded plugins and the gates their activation passes.</summary>
public sealed class PluginOfferGate : IPluginOfferGate
{
    /// <summary>Runs a plugin's activation gates.</summary>
    private readonly PluginActivator _activator;

    /// <summary>The plugins loaded at startup.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>Initializes a new instance of the <see cref="PluginOfferGate"/> class.</summary>
    /// <param name="activator">Runs a plugin's activation gates.</param>
    /// <param name="registry">The plugins loaded at startup.</param>
    public PluginOfferGate(PluginActivator activator, PluginRegistry registry)
    {
        _activator = activator;
        _registry = registry;
    }

    /// <inheritdoc/>
    public async Task<bool> IsSellingAsync(string pluginId, CancellationToken ct)
    {
        // A plugin that takes no fulfilment would never hear of the payment, so it sells nothing.
        if (Find(pluginId) is not { } plugin || !Fulfils(plugin))
        {
            return false;
        }

        // Asked by every anonymous catalogue read, so a refusal is not logged as a warning each time.
        var prepared = await _activator.ProbeAsync<IFulfilmentPlugin>(plugin, ct);
        return prepared.Outcome == PluginActivationOutcome.Activated;
    }

    /// <inheritdoc/>
    public bool IsInstalled(string pluginId) => Find(pluginId) is not null;

    /// <inheritdoc/>
    public bool NeverFulfils(string pluginId) => Find(pluginId) is { } plugin && !Fulfils(plugin);

    /// <summary>Whether a plugin is told about invoices: by its type or by the capability.</summary>
    /// <param name="plugin">The loaded plugin.</param>
    /// <returns><see langword="true"/> when it fulfils.</returns>
    private static bool Fulfils(LoadedPlugin plugin) =>
        plugin.Manifest.Type == PluginType.Fulfilment || plugin.Manifest.Declares(PluginCapabilities.Fulfilment);

    /// <summary>The loaded plugin with an id.</summary>
    /// <param name="pluginId">The id.</param>
    /// <returns>The plugin, or <see langword="null"/> when none with that id is loaded.</returns>
    private LoadedPlugin? Find(string pluginId) =>
        _registry.LoadedPlugins.FirstOrDefault(p => string.Equals(p.Manifest.Id, pluginId, StringComparison.Ordinal));
}
