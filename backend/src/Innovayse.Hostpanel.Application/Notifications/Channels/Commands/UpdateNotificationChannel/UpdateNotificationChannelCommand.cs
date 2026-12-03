using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Domain.Notifications.Enums;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.UpdateNotificationChannel;

/// <summary>Saves which event kinds one notification channel receives and the language of its messages.</summary>
/// <param name="Locale">The language; one of <see cref="NotificationChannelCatalogue.Locales"/>.</param>
/// <param name="EventKinds">The kinds; each one of <see cref="NotificationChannelCatalogue.StaffKinds"/>. Empty sends nothing.</param>
/// <param name="ClientAddressKind">
/// Which of a client's addresses the channel reaches clients at, or <see langword="null"/> (the default) to send nothing to
/// clients. A client is still messaged only at an address they agreed to.
/// </param>
/// <param name="ClientEventKinds">The kinds to tell clients about; each one of <see cref="NotificationChannelCatalogue.ClientKinds"/>.</param>
public sealed record UpdateNotificationChannelCommand(
    string Locale,
    IReadOnlyList<string> EventKinds,
    NotificationAddressKind? ClientAddressKind = null,
    IReadOnlyList<string>? ClientEventKinds = null)
{
    /// <summary>Gets the plugin id; taken from the route, never from the body.</summary>
    [JsonIgnore]
    public string PluginId { get; init; } = string.Empty;
}
