using Hostpanel.Sdk.Plugins.Accounting;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// An <see cref="IAccountingSyncPluginResolver"/> that answers with the plugins a test registered, in id order, instead of
/// whatever the host has loaded from its plugin folder. A fake port standing in for the plugin host.
/// </summary>
public sealed class FakeAccountingSyncPluginResolver : IAccountingSyncPluginResolver
{
    /// <summary>The plugins this resolver answers with, keyed by plugin id.</summary>
    private readonly SortedDictionary<string, IAccountingSyncPlugin> _plugins = new(StringComparer.Ordinal);

    /// <summary>Registers <paramref name="plugin"/> as an enabled accounting sync plugin.</summary>
    /// <param name="pluginId">The plugin id its records name.</param>
    /// <param name="plugin">The plugin to hand back for it.</param>
    public void Register(string pluginId, IAccountingSyncPlugin plugin) => _plugins[pluginId] = plugin;

    /// <inheritdoc/>
    public Task<IReadOnlyList<ActiveAccountingSyncPlugin>> ResolveAllAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ActiveAccountingSyncPlugin>>(
            _plugins.Select(p => new ActiveAccountingSyncPlugin(p.Key, p.Value)).ToList());

    /// <inheritdoc/>
    public Task<bool> IsActiveAsync(string pluginId, CancellationToken ct) => Task.FromResult(_plugins.ContainsKey(pluginId));

    /// <inheritdoc/>
    public Task<IReadOnlyList<string>> ListActiveIdsAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<string>>(_plugins.Keys.ToList());
}
