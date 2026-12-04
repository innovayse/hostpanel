using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Billing.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Billing.Commands.CheckPendingGatewayRefund;

/// <summary>
/// Asks the payment plugin now where a pending gateway refund of an invoice stands, through the same
/// <see cref="PendingGatewayRefundSettler"/> the scheduled pass uses, so the answer is applied exactly as it would be there:
/// a completed refund is recorded once, a failed one releases its amount, a pending one only notes the check.
/// </summary>
/// <remarks>
/// A refund that exists but belongs to another invoice is answered as not found, so the id of one invoice's refund cannot
/// be probed through another's. A plugin that cannot answer leaves the refund pending and the unchanged record is returned.
/// </remarks>
public sealed class CheckPendingGatewayRefundHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Applies the plugin's answer to the pending refund.</summary>
    private readonly PendingGatewayRefundSettler _settler;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="settler">Applies the plugin's answer to the pending refund.</param>
    public CheckPendingGatewayRefundHandler(IHostpanelDbContext context, PendingGatewayRefundSettler settler)
    {
        _context = context;
        _settler = settler;
    }

    /// <summary>Handles <see cref="CheckPendingGatewayRefundCommand"/>.</summary>
    /// <param name="cmd">The check command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success with the refund as it stands after the check, or <c>PENDING_GATEWAY_REFUND_NOT_FOUND</c> when the invoice
    /// has no such refund.
    /// </returns>
    public async Task<Result<PendingGatewayRefundDto>> HandleAsync(CheckPendingGatewayRefundCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var exists = await _context.PendingGatewayRefunds
            .AsNoTracking()
            .AnyAsync(r => r.Id == cmd.PendingRefundId && r.InvoiceId == cmd.InvoiceId, ct);
        if (!exists)
        {
            return Result<PendingGatewayRefundDto>.FailureCode(HostpanelErrorCodes.PENDING_GATEWAY_REFUND_NOT_FOUND);
        }

        await _settler.SettleAsync(cmd.PendingRefundId, ct);

        // Read afresh: the settler may have detached its staged changes after losing a race, and the answer must be
        // what the database holds.
        var record = await _context.PendingGatewayRefunds
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == cmd.PendingRefundId && r.InvoiceId == cmd.InvoiceId, ct);
        if (record is null)
        {
            return Result<PendingGatewayRefundDto>.FailureCode(HostpanelErrorCodes.PENDING_GATEWAY_REFUND_NOT_FOUND);
        }

        var currency = await _context.Invoices
            .AsNoTracking()
            .Where(i => i.Id == cmd.InvoiceId)
            .Select(i => i.Currency)
            .FirstAsync(ct);

        return Result<PendingGatewayRefundDto>.Success(InvoiceMapper.ToPendingRefundDto(record, currency));
    }
}
