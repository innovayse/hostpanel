using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Fulfilment;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Infrastructure.Plugins.Enums;
using Innovayse.Hostpanel.Infrastructure.Plugins.Extensions;

namespace Innovayse.Hostpanel.Infrastructure.Plugins;

/// <summary>
/// Resolves every enabled fulfilment plugin, by type or by the <c>fulfilment</c> capability, through
/// <see cref="PluginActivator"/>. A fulfilment plugin an admin
/// left off is a normal state, so it is skipped without a log line; a misconfigured one is logged by the activator.
/// </summary>
public sealed class FulfilmentPluginResolver : IFulfilmentPluginResolver
{
    /// <summary>Turns each fulfilment plugin into an instance once its settings allow it.</summary>
    private readonly PluginActivator _activator;

    /// <summary>Registry of plugins loaded at startup, read for the fulfilment ones.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>Initializes a new instance of the <see cref="FulfilmentPluginResolver"/> class.</summary>
    /// <param name="activator">Turns each fulfilment plugin into an instance once its settings allow it.</param>
    /// <param name="registry">Registry of plugins loaded at startup, read for the fulfilment ones.</param>
    public FulfilmentPluginResolver(PluginActivator activator, PluginRegistry registry)
    {
        _activator = activator;
        _registry = registry;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ActiveFulfilmentPlugin>> ResolveAllAsync(CancellationToken ct)
    {
        var active = new List<ActiveFulfilmentPlugin>();
        foreach (var plugin in Fulfilling())
        {
            var activation = await _activator.ActivateAsync<IFulfilmentPlugin>(plugin, ct);
            if (activation.Instance is not null)
            {
                active.Add(new ActiveFulfilmentPlugin(activation.PluginId, activation.Instance));
            }
        }

        return active;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> ResolveIdsAsync(CancellationToken ct)
    {
        var ids = new List<string>();
        foreach (var plugin in Fulfilling())
        {
            var prepared = await _activator.PrepareAsync<IFulfilmentPlugin>(plugin, ct);
            if (prepared.Outcome == PluginActivationOutcome.Activated)
            {
                ids.Add(prepared.PluginId);
            }
        }

        return ids;
    }

    /// <summary>
    /// The loaded plugins that are told about invoices, in id order. A plugin of the fulfilment type is one without saying
    /// so; any other says so with the capability.
    /// </summary>
    /// <returns>The plugins.</returns>
    private IEnumerable<LoadedPlugin> Fulfilling() =>
        _registry.LoadedPlugins
            .Where(p => p.Manifest.Type == PluginType.Fulfilment
                || p.Manifest.Declares(PluginCapabilities.Fulfilment))
            .OrderBy(p => p.Manifest.Id, StringComparer.Ordinal);
}
