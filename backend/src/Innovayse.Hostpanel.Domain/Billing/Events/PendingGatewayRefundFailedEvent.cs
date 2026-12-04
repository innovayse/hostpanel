using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing.Events;

/// <summary>
/// Raised when a <see cref="PendingGatewayRefund"/> ended without a payout (it expired or was declined), so the payer is told no
/// money was sent and the amount is available to refund again.
/// </summary>
/// <param name="PendingRefundId">The pending refund.</param>
/// <param name="InvoiceId">The invoice the refund was for.</param>
/// <param name="Amount">The amount, in the invoice currency.</param>
public sealed record PendingGatewayRefundFailedEvent(int PendingRefundId, int InvoiceId, decimal Amount) : IDomainEvent
{
    /// <summary>When the refund ended, UTC, given by whoever raised the event.</summary>
    public required DateTimeOffset OccurredAt { get; init; }
}
