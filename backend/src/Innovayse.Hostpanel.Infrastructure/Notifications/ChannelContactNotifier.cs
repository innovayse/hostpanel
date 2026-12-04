using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Notifications.Channels;
using Innovayse.Hostpanel.Application.Support.Common;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Infrastructure.Notifications;

/// <summary>
/// Announces a contact form enquiry on the notification channels that receive <c>contact.message</c>, through the
/// <see cref="NotificationOutbox"/>: the rows are written here and delivered in the background with retries, so the
/// visitor's request never waits on a channel and a channel outage never turns into a refusal.
/// </summary>
/// <remarks>
/// The message id is derived from the enquiry itself (name, e-mail address, message and send time), so the same
/// submission handled twice is announced once instead of retried blindly. The text carries only what staff need to
/// answer: the name, the e-mail address and the message. Writing the rows has its own short time limit, because it sits
/// on the visitor's request after the mail was already accepted.
/// </remarks>
public sealed class ChannelContactNotifier : IContactNotifier
{
    /// <summary>How long writing the rows may take on the visitor's request.</summary>
    public static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(8);

    /// <summary>Writes the rows.</summary>
    private readonly NotificationOutbox _outbox;

    /// <summary>The clock the event is stamped with.</summary>
    private readonly IClock _clock;

    /// <summary>Logger, for the case no channel receives enquiries.</summary>
    private readonly ILogger<ChannelContactNotifier> _logger;

    /// <summary>Initializes a new instance of the <see cref="ChannelContactNotifier"/> class.</summary>
    /// <param name="outbox">Writes the rows.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="logger">Logger.</param>
    public ChannelContactNotifier(NotificationOutbox outbox, IClock clock, ILogger<ChannelContactNotifier> logger)
    {
        _outbox = outbox;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="OperationCanceledException">Writing the rows outlived <see cref="WriteTimeout"/>, or <paramref name="ct"/> was cancelled; the caller logs it.</exception>
    public async Task NotifyAsync(ContactEnquiry enquiry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(enquiry);

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(WriteTimeout);

        var notice = new ChannelNotice(
            NotificationEventKinds.ContactMessage,
            string.Join('\n', enquiry.Name, enquiry.Email, enquiry.Message, enquiry.SubmittedAt),
            [enquiry.Name, enquiry.Email, enquiry.Message],
            null,
            null,
            _clock.UtcNow);
        var written = await _outbox.EnqueueAsync(notice, limit.Token);
        if (written == 0)
        {
            // Information, not a warning: running without a channel for enquiries is a supported setup, and the mail
            // already delivered the enquiry. Said here so "it never reached the chat" has an answer in the log.
            _logger.LogInformation(
                "Contact enquiry not queued for a notification channel: none receives contact messages, or it was queued before.");
        }
    }
}
