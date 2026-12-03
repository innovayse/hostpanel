namespace Innovayse.Hostpanel.Application.Billing.Commands.CheckPendingGatewayRefund;

/// <summary>Command for staff to ask the payment plugin now where a pending gateway refund of an invoice stands.</summary>
/// <param name="InvoiceId">The invoice the refund belongs to.</param>
/// <param name="PendingRefundId">The pending gateway refund to check.</param>
public sealed record CheckPendingGatewayRefundCommand(int InvoiceId, int PendingRefundId);
