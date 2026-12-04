using System.Linq.Expressions;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Notifications;

/// <summary>
/// One message about one business event, owed to one notification channel plugin, and how far its delivery has got:
/// the outbox row of the notification channels. Stored in the <c>NotificationDeliveries</c> table.
/// </summary>
/// <remarks>
/// <para>
/// The text is rendered once, when the row is written, in the language the channel is set to, so every attempt sends
/// the same words. The row keeps only what the message shows: never a secret, never a recipient address.
/// </para>
/// <para>
/// Delivery is at least once and idempotent on <see cref="EventId"/>: the pair of event id and plugin is unique, so an
/// event handled twice finds its row instead of writing a second one, and the channel is given the same id on every
/// attempt. <see cref="NextAttemptAt"/> is both the back-off (Pending) and the claim lease (Processing), as in the
/// fulfilment outbox.
/// </para>
/// </remarks>
public sealed class NotificationDelivery : BaseEntity, IAggregateRoot
{
    /// <summary>How many attempts a message gets before it is recorded as failed.</summary>
    public const int MaxAttempts = 6;

    /// <summary>The longest <see cref="EventId"/>.</summary>
    public const int EventIdMaxLength = 128;

    /// <summary>The longest <see cref="Kind"/>.</summary>
    public const int KindMaxLength = 64;

    /// <summary>The longest <see cref="Locale"/>.</summary>
    public const int LocaleMaxLength = 16;

    /// <summary>The longest <see cref="Text"/>.</summary>
    public const int TextMaxLength = 1000;

    /// <summary>The longest <see cref="Reference"/>.</summary>
    public const int ReferenceMaxLength = 64;

    /// <summary>The longest <see cref="AdminPath"/>.</summary>
    public const int AdminPathMaxLength = 256;

    /// <summary>The longest <see cref="LastErrorCode"/>.</summary>
    public const int ErrorCodeMaxLength = 64;

    /// <summary>The wait after the first failed attempt; each further failure doubles it.</summary>
    public static readonly TimeSpan InitialBackoff = TimeSpan.FromSeconds(30);

    /// <summary>The longest wait between two attempts, and the longest wait a channel may ask for.</summary>
    public static readonly TimeSpan MaxBackoff = TimeSpan.FromHours(6);

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private NotificationDelivery() { }

    /// <summary>Gets the stable id of the message, the channel's idempotency key.</summary>
    public string EventId { get; private set; } = string.Empty;

    /// <summary>Gets the id of the channel plugin, as its manifest declares it.</summary>
    public string PluginId { get; private set; } = string.Empty;

    /// <summary>Gets what happened, a kind of the SDK's notification catalogue.</summary>
    public string Kind { get; private set; } = string.Empty;

    /// <summary>Gets who the message is for.</summary>
    public NotificationDeliveryAudience Audience { get; private set; } = NotificationDeliveryAudience.Staff;

    /// <summary>
    /// Gets the client a <see cref="NotificationDeliveryAudience.Client"/> message is for, or <see langword="null"/> on a
    /// staff message. The address itself is never stored: it is read, with the client's consent, just before each attempt.
    /// </summary>
    public int? ClientId { get; private set; }

    /// <summary>Gets which of the client's addresses a client message goes to, or <see langword="null"/> on a staff message.</summary>
    public NotificationAddressKind? AddressKind { get; private set; }

    /// <summary>Gets the language <see cref="Text"/> is written in.</summary>
    public string Locale { get; private set; } = string.Empty;

    /// <summary>Gets the ready to send plain text.</summary>
    public string Text { get; private set; } = string.Empty;

    /// <summary>Gets the record number the message is about, or <see langword="null"/>.</summary>
    public string? Reference { get; private set; }

    /// <summary>Gets the path of the record in the admin panel (starting with <c>/</c>), or <see langword="null"/>.</summary>
    public string? AdminPath { get; private set; }

    /// <summary>Gets when the event happened (UTC).</summary>
    public DateTimeOffset OccurredAt { get; private set; }

    /// <summary>Gets where the delivery stands.</summary>
    public NotificationDeliveryStatus Status { get; private set; }

    /// <summary>Gets how many attempts have been started.</summary>
    public int Attempts { get; private set; }

    /// <summary>Gets when the row is next due (UTC): the next attempt while Pending, the end of the claim while Processing.</summary>
    public DateTimeOffset NextAttemptAt { get; private set; }

    /// <summary>
    /// Gets the short code of the latest failure (the channel's own reason code, or a host code such as
    /// <c>channel_error</c>), or <see langword="null"/>. Never the channel's own text.
    /// </summary>
    public string? LastErrorCode { get; private set; }

    /// <summary>Gets when the delivery reached a final status (UTC), or <see langword="null"/>.</summary>
    public DateTimeOffset? CompletedAt { get; private set; }

    /// <summary>Gets when the row was written (UTC); stamped on insert by the persistence interceptor.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Gets the filter for the rows a dispatcher may claim at <paramref name="now"/>.</summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns>The filter expression; the query form of <see cref="IsDue"/>.</returns>
    public static Expression<Func<NotificationDelivery, bool>> DueFilter(DateTimeOffset now) =>
        d => (d.Status == NotificationDeliveryStatus.Pending || d.Status == NotificationDeliveryStatus.Processing)
            && d.NextAttemptAt <= now;

    /// <summary>Creates a pending delivery, due at once.</summary>
    /// <param name="eventId">The stable id of the message.</param>
    /// <param name="pluginId">The channel plugin.</param>
    /// <param name="kind">What happened.</param>
    /// <param name="locale">The language of the text.</param>
    /// <param name="text">The ready to send text, cut to <see cref="TextMaxLength"/>.</param>
    /// <param name="reference">The record number, or <see langword="null"/>.</param>
    /// <param name="adminPath">The admin path of the record, or <see langword="null"/>.</param>
    /// <param name="occurredAt">When the event happened.</param>
    /// <param name="now">The current moment (UTC); the row is due from it.</param>
    /// <returns>A new, unsaved delivery.</returns>
    /// <exception cref="ArgumentException">A required value is empty or too long, or the admin path is not rooted.</exception>
    public static NotificationDelivery Create(
        string eventId,
        string pluginId,
        string kind,
        string locale,
        string text,
        string? reference,
        string? adminPath,
        DateTimeOffset occurredAt,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventId);
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(locale);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(eventId.Length, EventIdMaxLength, nameof(eventId));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(kind.Length, KindMaxLength, nameof(kind));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(locale.Length, LocaleMaxLength, nameof(locale));
        if (adminPath is not null && (!adminPath.StartsWith('/') || adminPath.StartsWith("//", StringComparison.Ordinal)
            || adminPath.Length > AdminPathMaxLength))
        {
            throw new ArgumentException("The admin path is a rooted path of the admin panel.", nameof(adminPath));
        }

        return new NotificationDelivery
        {
            EventId = eventId,
            PluginId = pluginId,
            Kind = kind,
            Locale = locale,
            Text = text.Length > TextMaxLength ? text[..TextMaxLength] : text,
            Reference = reference is { Length: > ReferenceMaxLength } ? reference[..ReferenceMaxLength] : reference,
            AdminPath = adminPath,
            OccurredAt = occurredAt.ToUniversalTime(),
            Status = NotificationDeliveryStatus.Pending,
            NextAttemptAt = now,
        };
    }

    /// <summary>
    /// Creates a pending message for one client, due at once. Only the client and the kind of address are kept; the address
    /// is read with the client's consent before each attempt, so an opt-out stops every message not yet sent.
    /// </summary>
    /// <param name="eventId">The stable id of the message; distinct from the staff message of the same event.</param>
    /// <param name="pluginId">The channel plugin.</param>
    /// <param name="kind">What happened.</param>
    /// <param name="locale">The language of the text.</param>
    /// <param name="text">The ready to send text.</param>
    /// <param name="reference">The record number, or <see langword="null"/>.</param>
    /// <param name="clientId">The client the message is for.</param>
    /// <param name="addressKind">Which of the client's addresses it goes to.</param>
    /// <param name="occurredAt">When the event happened.</param>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns>A new, unsaved delivery.</returns>
    /// <exception cref="ArgumentException">A required value is empty or too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The client id is not positive or the address kind is not defined.</exception>
    public static NotificationDelivery CreateForClient(
        string eventId,
        string pluginId,
        string kind,
        string locale,
        string text,
        string? reference,
        int clientId,
        NotificationAddressKind addressKind,
        DateTimeOffset occurredAt,
        DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(clientId);
        if (!Enum.IsDefined(addressKind))
        {
            throw new ArgumentOutOfRangeException(nameof(addressKind), "The address kind is not a defined value.");
        }

        var delivery = Create(eventId, pluginId, kind, locale, text, reference, null, occurredAt, now);
        delivery.Audience = NotificationDeliveryAudience.Client;
        delivery.ClientId = clientId;
        delivery.AddressKind = addressKind;
        return delivery;
    }

    /// <summary>
    /// Puts a failed row back in the queue at staff's request: due at once, with a fresh set of attempts. Only a
    /// <see cref="NotificationDeliveryStatus.Failed"/> row can be retried; a delivered or skipped one is final.
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <exception cref="InvalidOperationException">The row is not Failed.</exception>
    public void Retry(DateTimeOffset now)
    {
        if (Status != NotificationDeliveryStatus.Failed)
        {
            throw new InvalidOperationException($"Only a failed notification delivery can be retried; current status is {Status}.");
        }

        Status = NotificationDeliveryStatus.Pending;
        Attempts = 0;
        NextAttemptAt = now;
        CompletedAt = null;
    }

    /// <summary>How long to wait after a number of failed attempts: doubling from <see cref="InitialBackoff"/>, at most <see cref="MaxBackoff"/>.</summary>
    /// <param name="failedAttempts">How many attempts have failed; at least one.</param>
    /// <returns>The wait.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="failedAttempts"/> is less than one.</exception>
    public static TimeSpan BackoffAfter(int failedAttempts)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(failedAttempts, 1);

        var wait = InitialBackoff;
        for (var i = 1; i < failedAttempts && wait < MaxBackoff; i++)
        {
            wait *= 2;
        }

        return wait < MaxBackoff ? wait : MaxBackoff;
    }

    /// <summary>Tells whether a dispatcher may claim the row at <paramref name="now"/>; the same rule as <see cref="DueFilter"/>.</summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <returns><see langword="true"/> when due.</returns>
    public bool IsDue(DateTimeOffset now) =>
        Status is NotificationDeliveryStatus.Pending or NotificationDeliveryStatus.Processing && NextAttemptAt <= now;

    /// <summary>
    /// Claims a due row for one attempt. A row whose previous claim expired without an answer is not claimed: that silent
    /// attempt is recorded as a retry first (<c>attempt_abandoned</c>).
    /// </summary>
    /// <param name="now">The current moment (UTC).</param>
    /// <param name="lease">How long the claim holds.</param>
    /// <returns><see langword="true"/> when the caller now holds the row and calls the channel.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="lease"/> is not positive.</exception>
    /// <exception cref="InvalidOperationException">The row is not due.</exception>
    public bool Claim(DateTimeOffset now, TimeSpan lease)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lease, TimeSpan.Zero);
        if (!IsDue(now))
        {
            throw new InvalidOperationException($"A notification delivery in status {Status} is not due at {now:O}.");
        }

        if (Status == NotificationDeliveryStatus.Processing)
        {
            RecordRetry("attempt_abandoned", null, now);
            return false;
        }

        Status = NotificationDeliveryStatus.Processing;
        Attempts++;
        NextAttemptAt = now + lease;
        return true;
    }

    /// <summary>Records that the channel accepted the message.</summary>
    /// <param name="now">When it answered (UTC).</param>
    public void MarkDelivered(DateTimeOffset now)
    {
        Complete(NotificationDeliveryStatus.Delivered, null, now);
    }

    /// <summary>Records that the channel deliberately sent nothing.</summary>
    /// <param name="reason">The channel's reason code, or <see langword="null"/>.</param>
    /// <param name="now">When it answered (UTC).</param>
    public void MarkSkipped(string? reason, DateTimeOffset now)
    {
        Complete(NotificationDeliveryStatus.Skipped, reason, now);
    }

    /// <summary>Records that the channel refused the message for good.</summary>
    /// <param name="errorCode">The reason code.</param>
    /// <param name="now">When it answered (UTC).</param>
    public void MarkFailed(string errorCode, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        Complete(NotificationDeliveryStatus.Failed, errorCode, now);
    }

    /// <summary>
    /// Records that the claimed attempt did not send and may be tried again: after <paramref name="retryAfter"/> when the
    /// channel asked for a wait (never less than the host's back-off, never more than <see cref="MaxBackoff"/>), after the
    /// back-off otherwise, or as failed for good once <see cref="MaxAttempts"/> attempts are used up.
    /// </summary>
    /// <param name="errorCode">The reason code.</param>
    /// <param name="retryAfter">The wait the channel asked for, or <see langword="null"/>.</param>
    /// <param name="now">When the attempt ended (UTC).</param>
    public void MarkRetry(string errorCode, TimeSpan? retryAfter, DateTimeOffset now)
    {
        EnsureProcessing();
        RecordRetry(errorCode, retryAfter, now);
    }

    /// <summary>Records a retry: the error code, then the next due time or the final failure.</summary>
    /// <param name="errorCode">The reason code.</param>
    /// <param name="retryAfter">The wait the channel asked for, or <see langword="null"/>.</param>
    /// <param name="now">When the attempt ended (UTC).</param>
    private void RecordRetry(string errorCode, TimeSpan? retryAfter, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        LastErrorCode = Cut(errorCode);
        if (Attempts >= MaxAttempts)
        {
            Status = NotificationDeliveryStatus.Failed;
            CompletedAt = now;
            return;
        }

        var backoff = BackoffAfter(Math.Max(Attempts, 1));
        var wait = retryAfter is { } asked && asked > backoff ? asked : backoff;
        Status = NotificationDeliveryStatus.Pending;
        NextAttemptAt = now + (wait < MaxBackoff ? wait : MaxBackoff);
    }

    /// <summary>Moves a claimed row to a final status.</summary>
    /// <param name="status">The final status.</param>
    /// <param name="errorCode">The code to keep, or <see langword="null"/>.</param>
    /// <param name="now">When it ended (UTC).</param>
    private void Complete(NotificationDeliveryStatus status, string? errorCode, DateTimeOffset now)
    {
        EnsureProcessing();
        Status = status;
        LastErrorCode = errorCode is null ? null : Cut(errorCode);
        CompletedAt = now;
    }

    /// <summary>Cuts a code to <see cref="ErrorCodeMaxLength"/>.</summary>
    /// <param name="code">The code.</param>
    /// <returns>The code, at most <see cref="ErrorCodeMaxLength"/> characters.</returns>
    private static string Cut(string code) => code.Length > ErrorCodeMaxLength ? code[..ErrorCodeMaxLength] : code;

    /// <summary>Refuses an outcome for a row no dispatcher holds.</summary>
    /// <exception cref="InvalidOperationException">The row is not Processing.</exception>
    private void EnsureProcessing()
    {
        if (Status != NotificationDeliveryStatus.Processing)
        {
            throw new InvalidOperationException(
                $"Only a claimed (Processing) notification delivery can take an outcome; current status is {Status}.");
        }
    }
}
