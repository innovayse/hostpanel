using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Billing.Commands.LinkOrderServiceToInvoice;

/// <summary>Handles <see cref="LinkOrderServiceToInvoiceCommand"/>: attributes an order invoice's product line to its service.</summary>
public sealed class LinkOrderServiceToInvoiceHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    public LinkOrderServiceToInvoiceHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The invoice, product and service to link.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success (also when the line was already linked or none is left), or <c>INVOICE_NOT_FOUND</c>.</returns>
    public async Task<Result> HandleAsync(LinkOrderServiceToInvoiceCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var invoice = await _context.Invoices
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == cmd.InvoiceId, ct);
        if (invoice is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.INVOICE_NOT_FOUND);
        }

        if (invoice.AttributeProductLineToService(cmd.ProductId, cmd.ServiceId))
        {
            await _context.SaveChangesAsync(ct);
        }

        return Result.Success();
    }
}
