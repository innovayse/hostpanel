using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing.Events;

/// <summary>
/// A hosted gateway reported the payment an invoice was settled through as no longer paid. When the status read came back
/// <c>Reversed</c> and the invoice was plainly Paid, the host recorded the reversal and reopened the invoice before raising
/// this (<see cref="InvoiceReopened"/>). When it came back declined (which the contract also uses for a refund), or the
/// invoice was refunded or credited in part, the host cannot tell what happened, changes nothing and only tells staff.
/// The event is published once per session, after the save that records it, and only when the invoice shows no refund
/// through that gateway.
/// </summary>
/// <param name="InvoiceId">The invoice the session was opened for.</param>
/// <param name="ClientId">The client the invoice belongs to.</param>
/// <param name="Module">The payment plugin id that took the money.</param>
public sealed record GatewayPaymentReversedEvent(int InvoiceId, int ClientId, string Module) : IDomainEvent
{
    /// <summary>When the reversal was noticed, UTC, given by whoever raised the event.</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>
    /// Gets whether the host already reversed the payment and reopened the invoice, because the plugin's status read reported
    /// the payment as reversed (<c>GatewayPaymentState.Reversed</c>) and the invoice held nothing that made it ambiguous.
    /// <see langword="false"/> when only staff are told and nothing on the invoice changed.
    /// </summary>
    public bool InvoiceReopened { get; init; }
}
