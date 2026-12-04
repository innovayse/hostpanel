using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// DTO of a gateway refund the payment plugin accepted but has not paid out yet, as staff read it on the invoice. Names no
/// gateway and carries none of the plugin's own references.
/// </summary>
/// <param name="Id">Pending refund primary key.</param>
/// <param name="Amount">The amount refunded, in the invoice currency; reserved while the status is Pending.</param>
/// <param name="Currency">ISO 4217 code of the invoice currency.</param>
/// <param name="Status">Where the refund stands: Pending, Completed, Failed or NeedsAttention.</param>
/// <param name="CreatedAt">When the refund was started (UTC).</param>
/// <param name="CheckedAt">When the plugin was last asked about the refund (UTC); null if never.</param>
/// <param name="ResolvedAt">When the refund reached a final status (UTC); null while it is pending.</param>
/// <param name="ClaimUrl">The link the payee opens to receive the refund; null when there is none.</param>
/// <param name="AttentionReason">Why staff must resolve the refund by hand; null unless the status is NeedsAttention.</param>
public sealed record PendingGatewayRefundDto(
    int Id,
    decimal Amount,
    string Currency,
    PendingGatewayRefundStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CheckedAt,
    DateTimeOffset? ResolvedAt,
    string? ClaimUrl,
    string? AttentionReason);
