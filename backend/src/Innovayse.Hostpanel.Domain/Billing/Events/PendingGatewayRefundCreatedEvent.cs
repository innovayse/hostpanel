using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Billing.Events;

/// <summary>
/// Raised when a gateway refund was accepted but not paid out yet (<see cref="PendingGatewayRefund"/>), so the payer is told
/// the refund is on its way and, when the plugin gave one, where to claim it. Raised with the save that records the refund.
/// </summary>
/// <param name="PendingRefundId">The pending refund.</param>
/// <param name="InvoiceId">The invoice the refund is for.</param>
/// <param name="Amount">The amount, in the invoice currency.</param>
/// <param name="ClaimUrl">The link the payee opens to receive the refund, or <see langword="null"/> when there is none.</param>
public sealed record PendingGatewayRefundCreatedEvent(int PendingRefundId, int InvoiceId, decimal Amount, string? ClaimUrl) : IDomainEvent
{
    /// <summary>When the refund was started, UTC, given by whoever raised the event.</summary>
    public required DateTimeOffset OccurredAt { get; init; }
}
