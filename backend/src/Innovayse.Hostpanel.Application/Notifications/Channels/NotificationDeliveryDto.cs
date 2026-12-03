using Innovayse.Hostpanel.Domain.Notifications.Enums;

namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>One row of the admin notification delivery history.</summary>
/// <param name="Id">The delivery id.</param>
/// <param name="PluginId">The channel plugin.</param>
/// <param name="Kind">What happened.</param>
/// <param name="Audience">Who the message is for.</param>
/// <param name="ClientId">The client of a client message, or <see langword="null"/>.</param>
/// <param name="Locale">The language of the text.</param>
/// <param name="Text">
/// The stored text, or <see langword="null"/> for a website enquiry: an enquiry holds a visitor's own words and address,
/// so the history never shows it, whatever its status.
/// </param>
/// <param name="Reference">The record number, or <see langword="null"/>.</param>
/// <param name="Status">Where the delivery stands.</param>
/// <param name="Attempts">How many attempts were started.</param>
/// <param name="LastErrorCode">The short code of the latest failure, or <see langword="null"/>.</param>
/// <param name="OccurredAt">When the event happened (UTC).</param>
/// <param name="CreatedAt">When the row was written (UTC).</param>
/// <param name="NextAttemptAt">When the row is next due (UTC); meaningful while pending.</param>
/// <param name="CompletedAt">When it reached a final status (UTC), or <see langword="null"/>.</param>
/// <param name="CanRetry">Whether staff may put it back in the queue (only a failed row).</param>
public sealed record NotificationDeliveryDto(
    int Id,
    string PluginId,
    string Kind,
    NotificationDeliveryAudience Audience,
    int? ClientId,
    string Locale,
    string? Text,
    string? Reference,
    NotificationDeliveryStatus Status,
    int Attempts,
    string? LastErrorCode,
    DateTimeOffset OccurredAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset NextAttemptAt,
    DateTimeOffset? CompletedAt,
    bool CanRetry);
