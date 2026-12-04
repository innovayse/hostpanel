using Hostpanel.Sdk.Plugins.Accounting;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Infrastructure.Plugins.Enums;
using Innovayse.Hostpanel.Infrastructure.Plugins.Extensions;

namespace Innovayse.Hostpanel.Infrastructure.Plugins;

/// <summary>
/// Resolves the enabled accounting sync plugins through <see cref="PluginActivator"/>: only a loaded plugin whose manifest
/// declares <see cref="PluginCapabilities.AccountingSync"/> is considered, whatever its type, and the activator then checks
/// that its class implements <see cref="IAccountingSyncPlugin"/>, that an admin switched it on and that it is configured.
/// A plugin left off is a normal state and is skipped without a log line; a misconfigured one is logged by the activator.
/// </summary>
public sealed class AccountingSyncPluginResolver : IAccountingSyncPluginResolver
{
    /// <summary>Turns each accounting plugin into an instance once its settings allow it.</summary>
    private readonly PluginActivator _activator;

    /// <summary>Registry of plugins loaded at startup, read for the ones that declare the capability.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>The ids <see cref="ListActiveIdsAsync"/> found, kept for the rest of the scope; <see langword="null"/> until asked.</summary>
    private IReadOnlyList<string>? _activeIds;

    /// <summary>Initializes a new instance of the <see cref="AccountingSyncPluginResolver"/> class.</summary>
    /// <param name="activator">Turns each accounting plugin into an instance once its settings allow it.</param>
    /// <param name="registry">Registry of plugins loaded at startup.</param>
    public AccountingSyncPluginResolver(PluginActivator activator, PluginRegistry registry)
    {
        _activator = activator;
        _registry = registry;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ActiveAccountingSyncPlugin>> ResolveAllAsync(CancellationToken ct)
    {
        var active = new List<ActiveAccountingSyncPlugin>();
        foreach (var plugin in Declaring())
        {
            var activation = await _activator.ActivateAsync<IAccountingSyncPlugin>(plugin, ct);
            if (activation.Instance is not null)
            {
                active.Add(new ActiveAccountingSyncPlugin(activation.PluginId, activation.Instance));
            }
        }

        return active;
    }

    /// <inheritdoc/>
    public async Task<bool> IsActiveAsync(string pluginId, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);

        var plugin = _registry.Find(pluginId);
        if (plugin is null || !plugin.Manifest.Declares(PluginCapabilities.AccountingSync))
        {
            return false;
        }

        return await PassesEveryGateAsync(plugin, ct);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> ListActiveIdsAsync(CancellationToken ct)
    {
        // Scoped: the first save of the scope answers for every later one, so a request that saves many documents reads
        // the plugin settings once.
        if (_activeIds is not null)
        {
            return _activeIds;
        }

        var ids = new List<string>();
        foreach (var plugin in Declaring())
        {
            if (await PassesEveryGateAsync(plugin, ct))
            {
                ids.Add(plugin.Manifest.Id);
            }
        }

        _activeIds = ids;
        return _activeIds;
    }

    /// <summary>Runs every gate of the activation without building the plugin, so the answer never runs plugin code.</summary>
    /// <param name="plugin">The loaded plugin, already known to declare the capability.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the plugin would be activated.</returns>
    private async Task<bool> PassesEveryGateAsync(LoadedPlugin plugin, CancellationToken ct)
    {
        var prepared = await _activator.PrepareAsync<IAccountingSyncPlugin>(plugin, ct);
        return prepared.Outcome == PluginActivationOutcome.Activated;
    }

    /// <summary>The loaded plugins whose manifest declares the capability, in plugin id order.</summary>
    /// <returns>The plugins.</returns>
    private IEnumerable<LoadedPlugin> Declaring()
    {
        return _registry.LoadedPlugins
            .Where(plugin => plugin.Manifest.Declares(PluginCapabilities.AccountingSync))
            .OrderBy(plugin => plugin.Manifest.Id, StringComparer.Ordinal);
    }
}
