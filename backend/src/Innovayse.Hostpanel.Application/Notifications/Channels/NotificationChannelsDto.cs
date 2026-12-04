namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>What the admin notification channels page shows.</summary>
/// <param name="Kinds">The event kinds staff may choose, in display order.</param>
/// <param name="Locales">The languages messages can be written in.</param>
/// <param name="Channels">The installed channel plugins with what staff chose for each.</param>
/// <param name="ClientKinds">The event kinds staff may choose to tell clients about, in display order.</param>
public sealed record NotificationChannelsDto(
    IReadOnlyList<string> Kinds,
    IReadOnlyList<string> Locales,
    IReadOnlyList<NotificationChannelDto> Channels,
    IReadOnlyList<string> ClientKinds);
