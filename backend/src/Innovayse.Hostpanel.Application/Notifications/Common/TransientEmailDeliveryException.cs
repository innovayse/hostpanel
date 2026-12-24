namespace Innovayse.Hostpanel.Application.Notifications.Common;

/// <summary>
/// Thrown by <c>SendEmailHandler</c> after a keyed mail met a transient relay failure and the failure was saved on its log row.
/// The handler chain that dispatched the mail is a queued one, so the bus's delivery retry policy replays it with backoff;
/// the keyed log row is reclaimed on every replay and the mail is sent at most once.
/// </summary>
public sealed class TransientEmailDeliveryException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="TransientEmailDeliveryException"/> class.</summary>
    /// <param name="message">What failed, without the relay's own wording.</param>
    public TransientEmailDeliveryException(string message)
        : base(message)
    {
    }
}
