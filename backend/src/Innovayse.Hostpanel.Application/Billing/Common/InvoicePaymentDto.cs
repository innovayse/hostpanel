namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>How an invoice is, or is to be, paid.</summary>
/// <param name="Method">The method to show (<c>Invoice.DisplayedPaymentMethod</c>): bank transfer while one is awaited, otherwise the recorded one; null when there is none.</param>
/// <param name="RecordedMethod">The method stored on the invoice, which an editing form starts from so saving never stores a derived one; null when not specified.</param>
/// <param name="GatewayTransactionId">Payment gateway reference; null when unpaid.</param>
public sealed record InvoicePaymentDto(string? Method, string? RecordedMethod, string? GatewayTransactionId);
