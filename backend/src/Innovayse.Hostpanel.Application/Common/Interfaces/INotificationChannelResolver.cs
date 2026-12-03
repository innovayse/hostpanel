using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Notifications.Channels;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Finds the installed notification channel plugins (those that declare the <c>notificationChannel</c> capability) and
/// activates one with its own integration settings. Implemented in Infrastructure over the plugin registry and activator.
/// </summary>
public interface INotificationChannelResolver
{
    /// <summary>Lists every loaded plugin that declares the capability, whether or not it is switched on.</summary>
    /// <returns>The channels in plugin id order.</returns>
    public IReadOnlyList<NotificationChannelInfo> ListInstalled();

    /// <summary>Activates one channel plugin.</summary>
    /// <param name="pluginId">The plugin id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The plugin, ready to be called; <see langword="null"/> when no such channel is loaded, or it is switched off,
    /// misconfigured or does not implement the contract.
    /// </returns>
    public Task<INotificationChannelPlugin?> ActivateAsync(string pluginId, CancellationToken ct);
}
