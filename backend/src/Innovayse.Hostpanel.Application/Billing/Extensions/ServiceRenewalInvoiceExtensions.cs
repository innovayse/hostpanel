using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Application.Billing.Extensions;

/// <summary>Decisions read from a <see cref="ServiceRenewalInvoiceDto"/>.</summary>
public static class ServiceRenewalInvoiceExtensions
{
    /// <summary>Whether the invoice is paid (also partly refunded since) or its payment is on its way.</summary>
    /// <param name="invoice">The renewal invoice.</param>
    /// <returns><see langword="true"/> when the money arrived or is expected.</returns>
    public static bool IsPaidOrPaymentPending(this ServiceRenewalInvoiceDto invoice)
    {
        ArgumentNullException.ThrowIfNull(invoice);

        return Invoice.PaidStatuses.Contains(invoice.Status) || invoice.Status == InvoiceStatus.PaymentPending;
    }
}
