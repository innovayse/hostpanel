using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Orders.Common;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Orders.Queries.GetMyInvoicePayer;

/// <summary>
/// Reads who pays for the order behind one of the calling client's own invoices, refusing every invoice that is not theirs.
/// </summary>
/// <remarks>
/// The client area shows an order only through its invoice, so the invoice is what the client names. An invoice no order was placed
/// for is an ordinary answer with nothing in it, not a failure: the page of such an invoice simply has no payer to show.
/// </remarks>
public sealed class GetMyInvoicePayerHandler
{
    /// <summary>The rule that says a client may only touch their own invoices.</summary>
    private readonly IInvoiceOwnership _ownership;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes a new instance of <see cref="GetMyInvoicePayerHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only touch their own invoices.</param>
    /// <param name="context">The module's data context.</param>
    public GetMyInvoicePayerHandler(IInvoiceOwnership ownership, IHostpanelDbContext context)
    {
        _ownership = ownership;
        _context = context;
    }

    /// <summary>Handles <see cref="GetMyInvoicePayerQuery"/>.</summary>
    /// <param name="query">The query. It names no account: this reads the caller's own invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order and its payer, or <c>INVOICE_NOT_FOUND</c> when the invoice is not the caller's.</returns>
    /// <exception cref="UnauthorizedAccessException">Thrown when the request carries no subject.</exception>
    public async Task<Result<InvoicePayerDto>> HandleAsync(GetMyInvoicePayerQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var ownershipOutcome = await _ownership.RequireOwnedByCallerAsync(query.InvoiceId, ct);
        if (ownershipOutcome.IsFailure)
        {
            return Result<InvoicePayerDto>.FailureCode(ownershipOutcome.ErrorCode!);
        }

        var payer = await _context.Orders
            .AsNoTracking()
            .Where(o => o.InvoiceId == query.InvoiceId)
            .OrderBy(o => o.Id)
            .Select(o => new InvoicePayerDto(
                o.Id,
                o.OrderNumber,
                o.PayerFirstName == null
                    ? null
                    : new ContactPersonDto(o.PayerFirstName, o.PayerLastName!, o.PayerPhone, o.PayerEmail!)))
            .FirstOrDefaultAsync(ct);

        return Result.Success(payer ?? new InvoicePayerDto(OrderId: null, OrderNumber: null, Payer: null));
    }
}
