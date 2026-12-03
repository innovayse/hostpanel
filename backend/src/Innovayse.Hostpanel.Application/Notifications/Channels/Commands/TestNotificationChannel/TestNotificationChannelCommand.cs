namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.TestNotificationChannel;

/// <summary>Sends one test message through a notification channel, now and not through the outbox.</summary>
/// <param name="PluginId">The channel plugin id.</param>
public sealed record TestNotificationChannelCommand(string PluginId);
