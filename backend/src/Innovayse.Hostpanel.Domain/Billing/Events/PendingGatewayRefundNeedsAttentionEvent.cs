using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing.Events;

/// <summary>
/// Raised when the gateway paid out a <see cref="PendingGatewayRefund"/> but the invoice refused to record it, so staff must
/// resolve it by hand; its amount stays reserved.
/// </summary>
/// <param name="PendingRefundId">The pending refund.</param>
/// <param name="InvoiceId">The invoice the refund was for.</param>
/// <param name="Amount">The amount, in the invoice currency.</param>
/// <param name="Module">The payment plugin id that refunded.</param>
/// <param name="Reason">Why the invoice refused to record it.</param>
public sealed record PendingGatewayRefundNeedsAttentionEvent(
    int PendingRefundId, int InvoiceId, decimal Amount, string Module, string Reason) : IDomainEvent
{
    /// <summary>When the refund was moved to manual attention, UTC, given by whoever raised the event.</summary>
    public required DateTimeOffset OccurredAt { get; init; }
}
