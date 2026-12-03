using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// A refund the payment gateway accepted but has not paid out yet, as the client area shows it on the client's own
/// invoice. The gateway, its references and the operator's notes are not part of it.
/// </summary>
/// <param name="Amount">The amount being refunded, in the invoice currency.</param>
/// <param name="Currency">ISO 4217 code of the invoice.</param>
/// <param name="Status">Where the refund stands.</param>
/// <param name="CreatedAt">When the refund was started (UTC).</param>
/// <param name="ClaimUrl">The absolute HTTPS link the client opens to receive the refund; null when there is none or the stored one is not acceptable.</param>
public sealed record MyPendingRefundDto(
    decimal Amount,
    string Currency,
    PendingGatewayRefundStatus Status,
    DateTimeOffset CreatedAt,
    string? ClaimUrl);
