namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>One business event the host tells the client it is about through the channels, before it is rendered per channel.</summary>
/// <param name="Kind">What happened, a kind of <see cref="NotificationChannelCatalogue.ClientKinds"/>.</param>
/// <param name="NaturalKey">
/// What makes this event one event: the same value every time the same event is handled, never a clock or a random
/// value. The message id is derived from it and the client audience, so it never equals the staff message's id.
/// </param>
/// <param name="ClientId">The client the message is for.</param>
/// <param name="TextValues">The values the kind's client text puts in, in order.</param>
/// <param name="Reference">The record number the message shows, or <see langword="null"/>.</param>
/// <param name="OccurredAt">When the event happened.</param>
public sealed record ClientChannelNotice(
    string Kind,
    string NaturalKey,
    int ClientId,
    IReadOnlyList<string> TextValues,
    string? Reference,
    DateTimeOffset OccurredAt);
