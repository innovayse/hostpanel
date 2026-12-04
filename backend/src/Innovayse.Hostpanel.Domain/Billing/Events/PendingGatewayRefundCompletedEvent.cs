using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing.Events;

/// <summary>Raised when a <see cref="PendingGatewayRefund"/> was paid out, so the payer is told the money has been sent.</summary>
/// <param name="PendingRefundId">The pending refund.</param>
/// <param name="InvoiceId">The invoice the refund is for.</param>
/// <param name="Amount">The amount, in the invoice currency.</param>
public sealed record PendingGatewayRefundCompletedEvent(int PendingRefundId, int InvoiceId, decimal Amount) : IDomainEvent
{
    /// <summary>When the refund was paid out, UTC, given by whoever raised the event.</summary>
    public required DateTimeOffset OccurredAt { get; init; }
}
