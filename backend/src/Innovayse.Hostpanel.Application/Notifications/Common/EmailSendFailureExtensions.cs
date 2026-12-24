using Innovayse.Hostpanel.Domain.Notifications.Enums;

namespace Innovayse.Hostpanel.Application.Notifications.Common;

/// <summary>Tells a failure that may clear by itself from one that will repeat on every attempt.</summary>
public static class EmailSendFailureExtensions
{
    /// <summary>
    /// Whether the failure is transient: the relay was unreachable, did not answer in time, or deferred the message
    /// (SMTP 4xx, recorded as <see cref="EmailSendFailure.RelayUnreachable"/>). A transient failure is retried; every other failure (a refused recipient, credentials or message,
    /// SMTP 5xx such as 5.1.1 "User unknown") repeats unchanged and goes to staff instead.
    /// </summary>
    /// <param name="failure">The reason the relay did not accept the message.</param>
    /// <returns><see langword="true"/> when trying again later can succeed.</returns>
    public static bool IsTransient(this EmailSendFailure failure)
    {
        return failure is EmailSendFailure.RelayUnreachable or EmailSendFailure.Timeout;
    }
}
