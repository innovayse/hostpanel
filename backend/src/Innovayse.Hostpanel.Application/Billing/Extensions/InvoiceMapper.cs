using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Domain.Billing;

namespace Innovayse.Hostpanel.Application.Billing.Extensions;

/// <summary>
/// Maps a domain <see cref="Invoice"/> to <see cref="InvoiceDto"/> (the admin read, <c>GetInvoiceHandler</c>)
/// and to <see cref="MyInvoiceDto"/> (the client-facing reads, <c>GetMyInvoiceHandler</c>,
/// <c>GetMyInvoicesHandler</c> and <c>GetMyServiceInvoicesHandler</c>), so a field added to either
/// DTO is added once rather than in several places that quietly drift apart.
/// </summary>
public static class InvoiceMapper
{
    /// <summary>Maps a domain invoice to a full DTO.</summary>
    /// <param name="invoice">The domain invoice.</param>
    /// <param name="clientName">Display name of the owning client.</param>
    /// <param name="pendingRefunds">The invoice's gateway refunds that were accepted but not paid out yet or have ended; the ones still pending hold their amount out of what can be refunded and credited.</param>
    /// <returns>The mapped DTO.</returns>
    public static InvoiceDto MapToDto(Invoice invoice, string clientName, IReadOnlyList<PendingGatewayRefund> pendingRefunds)
    {
        ArgumentNullException.ThrowIfNull(pendingRefunds);

        var reserved = pendingRefunds.Where(r => r.HoldsReservation).Sum(r => r.Amount);

        return new(
            invoice.Id,
            invoice.ClientId,
            clientName,
            invoice.Status,
            invoice.Currency,
            new InvoiceDatesDto(invoice.InvoiceDate, invoice.DueDate, invoice.CreatedAt, invoice.PaidAt),
            new InvoiceAmountsDto(invoice.SubTotal, invoice.Credit, invoice.Tax, invoice.TaxRate, invoice.Total),
            invoice.AmountDue,
            Math.Max(0m, invoice.RefundableAmount - reserved),
            Math.Max(0m, invoice.CreditableAmount - reserved),
            invoice.IsCreditTopUp,
            invoice.ReverseCharge,
            invoice.ClientVatNumber,
            new InvoicePaymentDto(invoice.DisplayedPaymentMethod, invoice.PaymentMethod, invoice.GatewayTransactionId),
            invoice.Notes,
            invoice.Items.Select(ToItemDto).ToList(),
            invoice.Transactions.Select(t => new InvoiceTransactionDto(
                t.Id, t.Date, t.Gateway, t.TransactionId, t.Amount, t.Fees, t.Type, t.Notes))
                         .ToList(),
            pendingRefunds.Select(r => ToPendingRefundDto(r, invoice.Currency)).ToList());
    }

    /// <summary>Maps a pending gateway refund to <see cref="PendingGatewayRefundDto"/>.</summary>
    /// <param name="refund">The pending refund.</param>
    /// <param name="currency">ISO 4217 code of the invoice currency.</param>
    /// <returns>The mapped DTO.</returns>
    public static PendingGatewayRefundDto ToPendingRefundDto(PendingGatewayRefund refund, string currency)
    {
        ArgumentNullException.ThrowIfNull(refund);

        return new(
            refund.Id, refund.Amount, currency, refund.Status, refund.CreatedAt, refund.CheckedAt, refund.ResolvedAt, refund.ClaimUrl,
            refund.AttentionReason);
    }

    /// <summary>
    /// Maps a domain invoice to the client's own <see cref="MyInvoiceDto"/>, which carries no
    /// gateway reference, fee or staff note.
    /// </summary>
    /// <param name="invoice">The domain invoice, with its items and transactions loaded.</param>
    /// <returns>The mapped DTO.</returns>
    public static MyInvoiceDto MapToMyDto(Invoice invoice) =>
        new(
            invoice.Id,
            invoice.Status,
            invoice.Currency,
            invoice.InvoiceDate,
            invoice.DueDate,
            invoice.CreatedAt,
            invoice.PaidAt,
            invoice.Total,
            invoice.SubTotal,
            invoice.Tax,
            invoice.TaxRate,
            invoice.Credit,
            invoice.AmountDue,
            invoice.IsCreditTopUp,
            invoice.ReverseCharge,
            invoice.ClientVatNumber,
            invoice.IsBankTransferPending,
            invoice.DisplayedPaymentMethod,
            invoice.Items.Select(ToItemDto).ToList(),
            invoice.Transactions.Select(t => new MyInvoiceTransactionDto(t.Id, t.Date, t.Amount, t.Type)).ToList());

    /// <summary>Maps one invoice line to <see cref="InvoiceItemDto"/>.</summary>
    /// <param name="item">The invoice line.</param>
    /// <returns>The mapped DTO.</returns>
    private static InvoiceItemDto ToItemDto(InvoiceItem item) =>
        new(
            item.Id,
            item.Description,
            item.UnitPrice,
            item.Quantity,
            item.Amount,
            item.DiscountPercent,
            item.TaxRate,
            item.TaxAmount,
            item.ProductSnapshot?.Sku);
}
