namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>An installed notification channel plugin, as staff see it.</summary>
/// <param name="PluginId">The plugin id from its manifest.</param>
/// <param name="Name">The plugin's display name from its manifest.</param>
public sealed record NotificationChannelInfo(string PluginId, string Name);
