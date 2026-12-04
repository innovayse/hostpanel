using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Notifications.Channels;

namespace Innovayse.Hostpanel.Infrastructure.Plugins;

/// <summary>
/// Finds the loaded plugins that declare <see cref="PluginCapabilities.NotificationChannel"/> and activates one through
/// <see cref="PluginActivator"/>, which reads its integration settings. A channel staff left off is a normal state and is
/// skipped quietly; a misconfigured one is logged by the activator.
/// </summary>
public sealed class NotificationChannelResolver : INotificationChannelResolver
{
    /// <summary>Turns a plugin into an instance once its settings allow it.</summary>
    private readonly PluginActivator _activator;

    /// <summary>Registry of the loaded plugins.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>Initializes a new instance of the <see cref="NotificationChannelResolver"/> class.</summary>
    /// <param name="activator">Turns a plugin into an instance once its settings allow it.</param>
    /// <param name="registry">Registry of the loaded plugins.</param>
    public NotificationChannelResolver(PluginActivator activator, PluginRegistry registry)
    {
        _activator = activator;
        _registry = registry;
    }

    /// <inheritdoc/>
    public IReadOnlyList<NotificationChannelInfo> ListInstalled()
    {
        return _registry.LoadedPlugins
            .Where(IsChannel)
            .OrderBy(plugin => plugin.Manifest.Id, StringComparer.Ordinal)
            .Select(plugin => new NotificationChannelInfo(plugin.Manifest.Id, plugin.Manifest.Name))
            .ToList();
    }

    /// <inheritdoc/>
    public async Task<INotificationChannelPlugin?> ActivateAsync(string pluginId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pluginId);

        if (_registry.Find(pluginId) is not { } plugin || !IsChannel(plugin))
        {
            return null;
        }

        var activation = await _activator.ActivateAsync<INotificationChannelPlugin>(plugin, ct);
        return activation.Instance;
    }

    /// <summary>Tells whether a loaded plugin declares the capability.</summary>
    /// <param name="plugin">The plugin.</param>
    /// <returns><see langword="true"/> for a notification channel.</returns>
    private static bool IsChannel(LoadedPlugin plugin) =>
        plugin.Manifest.Capabilities.Contains(PluginCapabilities.NotificationChannel, StringComparer.Ordinal);
}
