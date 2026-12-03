namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>One business event the host tells its notification channels about, before it is rendered per channel.</summary>
/// <param name="Kind">What happened, a kind of <see cref="NotificationChannelCatalogue.StaffKinds"/>.</param>
/// <param name="NaturalKey">
/// What makes this event one event: the same value every time the same event is handled (for example the invoice id
/// for a paid invoice), never a clock or a random value. The message id is derived from it.
/// </param>
/// <param name="TextValues">The values the kind's text puts in, in order.</param>
/// <param name="Reference">The record number the message shows, or <see langword="null"/>.</param>
/// <param name="AdminPath">The rooted admin panel path of the record, or <see langword="null"/>.</param>
/// <param name="OccurredAt">When the event happened.</param>
public sealed record ChannelNotice(
    string Kind,
    string NaturalKey,
    IReadOnlyList<string> TextValues,
    string? Reference,
    string? AdminPath,
    DateTimeOffset OccurredAt);
