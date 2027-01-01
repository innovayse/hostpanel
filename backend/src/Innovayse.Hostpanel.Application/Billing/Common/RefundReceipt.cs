using Innovayse.Hostpanel.Domain.Billing;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>Names the refund a refund command made, so a caller that documents it never has to guess which one it was.</summary>
/// <param name="Reference">The reference the refund carries on the ledger, or will carry once it is paid out.</param>
/// <param name="PendingRefundId">
/// The <see cref="PendingGatewayRefund"/> that holds the refund while the gateway has not paid it out; null when it is already recorded.
/// </param>
public sealed record RefundReceipt(string Reference, int? PendingRefundId = null);
