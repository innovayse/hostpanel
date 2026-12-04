using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// Reads what the gateway refunds still waiting for their payout, or paid out without the invoice recording them (waiting for
/// staff), hold of an invoice. They live outside the invoice aggregate,
/// so every cap that gives money back (a refund, a credit note) and every automatic reversal asks here before it acts.
/// </summary>
public static class PendingGatewayRefundQueries
{
    /// <summary>What refunds still waiting for their payout hold of an invoice, through one gateway or through all.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="module">The plugin id, or <see langword="null"/> for every gateway.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reserved amount, in the invoice currency; zero when nothing is pending.</returns>
    public static async Task<decimal> ReservedByPendingRefundsAsync(
        this IHostpanelDbContext context, int invoiceId, string? module, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);

        var pending = context.PendingGatewayRefunds
            .AsNoTracking()
            .Where(PendingGatewayRefund.ReservesAmount)
            .Where(r => r.InvoiceId == invoiceId);
        if (module is not null)
        {
            pending = pending.Where(r => r.GatewayModuleId == module);
        }

        return await pending.SumAsync(r => r.Amount, ct);
    }

    /// <summary>Whether any gateway refund of an invoice is still waiting for its payout or for staff to record it.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> while at least one holds its amount.</returns>
    public static Task<bool> HasPendingGatewayRefundAsync(this IHostpanelDbContext context, int invoiceId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.PendingGatewayRefunds
            .AsNoTracking()
            .Where(PendingGatewayRefund.ReservesAmount)
            .AnyAsync(r => r.InvoiceId == invoiceId, ct);
    }
}
