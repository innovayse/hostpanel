using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing.Events;

/// <summary>
/// Raised once when a <see cref="PendingGatewayRefund"/> has been waiting for its gateway for an unusual time; the host keeps
/// asking the gateway, and staff are told so they can follow it up.
/// </summary>
/// <param name="PendingRefundId">The pending refund.</param>
/// <param name="InvoiceId">The invoice the refund is for.</param>
/// <param name="Amount">The amount, in the invoice currency.</param>
/// <param name="Module">The payment plugin id that refunds.</param>
/// <param name="PendingHours">Whole hours the refund has been pending.</param>
public sealed record PendingGatewayRefundOverdueEvent(
    int PendingRefundId, int InvoiceId, decimal Amount, string Module, int PendingHours) : IDomainEvent
{
    /// <summary>When the alert was raised, UTC, given by whoever raised the event.</summary>
    public required DateTimeOffset OccurredAt { get; init; }
}
