using Innovayse.Hostpanel.Domain.Notifications.Enums;

namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>One installed notification channel and what staff chose for it.</summary>
/// <param name="PluginId">The plugin id.</param>
/// <param name="Name">The plugin's display name.</param>
/// <param name="Available">Whether the plugin is switched on and configured, so it can send now.</param>
/// <param name="Locale">The language its messages are written in.</param>
/// <param name="EventKinds">The event kinds it receives; empty until staff choose.</param>
/// <param name="ClientAddressKind">Which of a client's addresses it reaches clients at, or <see langword="null"/> when it sends nothing to clients.</param>
/// <param name="ClientEventKinds">The event kinds it tells clients about.</param>
public sealed record NotificationChannelDto(
    string PluginId,
    string Name,
    bool Available,
    string Locale,
    IReadOnlyList<string> EventKinds,
    NotificationAddressKind? ClientAddressKind,
    IReadOnlyList<string> ClientEventKinds);
