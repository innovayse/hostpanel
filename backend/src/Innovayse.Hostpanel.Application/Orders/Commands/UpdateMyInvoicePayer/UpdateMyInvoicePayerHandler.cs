using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Orders.Commands.UpdateMyInvoicePayer;

/// <summary>
/// Corrects who pays for the order behind one of the calling client's own invoices, refusing every invoice that is not theirs.
/// Allowed at any status of the order: it is a record of the person, no money moves by it.
/// </summary>
public sealed class UpdateMyInvoicePayerHandler
{
    /// <summary>The rule that says a client may only touch their own invoices.</summary>
    private readonly IInvoiceOwnership _ownership;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Parses the phone number into the form it is stored in.</summary>
    private readonly IPhoneNumberNormalizer _phones;

    /// <summary>Records the activity log line, saved with the change it describes.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Initializes a new instance of <see cref="UpdateMyInvoicePayerHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only touch their own invoices.</param>
    /// <param name="context">The module's data context.</param>
    /// <param name="phones">Parses the phone number into the form it is stored in.</param>
    /// <param name="activity">Records the activity log line, saved with the change it describes.</param>
    public UpdateMyInvoicePayerHandler(
        IInvoiceOwnership ownership, IHostpanelDbContext context, IPhoneNumberNormalizer phones, IActivityLogger activity)
    {
        _ownership = ownership;
        _context = context;
        _phones = phones;
        _activity = activity;
    }

    /// <summary>Handles <see cref="UpdateMyInvoicePayerCommand"/>.</summary>
    /// <param name="cmd">The command. It names no account: this acts on the caller's own invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or <c>INVOICE_NOT_FOUND</c> when the invoice is not the caller's, or <c>ORDER_NOT_FOUND</c> when no order was placed
    /// for it.
    /// </returns>
    /// <exception cref="UnauthorizedAccessException">Thrown when the request carries no subject.</exception>
    public async Task<Result> HandleAsync(UpdateMyInvoicePayerCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var ownershipOutcome = await _ownership.RequireOwnedByCallerAsync(cmd.InvoiceId, ct);
        if (ownershipOutcome.IsFailure)
        {
            return ownershipOutcome;
        }

        // The same order GetMyInvoicePayer reads.
        var order = await _context.Orders
            .Where(o => o.InvoiceId == cmd.InvoiceId)
            .OrderBy(o => o.Id)
            .FirstOrDefaultAsync(ct);
        if (order is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.ORDER_NOT_FOUND);
        }

        order.SetPayer(cmd.Payer.ToStored(_phones));

        // Names no person: the log is read by more people than the payer is.
        await _activity.RecordAsync(
            new ActivityLogEntry(order.ClientId, $"Changed Order Payer - Order ID: {order.Id}, Order: {order.OrderNumber}"), ct);
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
