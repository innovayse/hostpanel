using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Billing.Commands.DispatchAccountingEventsNow;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Billing.Commands.RetryAccountingEvent;

/// <summary>
/// Handles <see cref="RetryAccountingEventCommand"/>: resets a failed record through
/// <see cref="Domain.Billing.AccountingEventRecord.Retry"/>, records the action in the activity log in the same save, and
/// kicks one dispatch pass so the plugin hears about it in seconds. The later events of the same document, held back by
/// the failed one, then follow it in order.
/// </summary>
public sealed class RetryAccountingEventHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Records the activity log line for this action, saved with the change it describes.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>The current moment (UTC); the retried record is due from it.</summary>
    private readonly IClock _clock;

    /// <summary>Starts the extra dispatch pass once the reset is saved.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="activity">Records the activity log line for this action.</param>
    /// <param name="clock">The current moment (UTC).</param>
    /// <param name="bus">Starts the extra dispatch pass once the reset is saved.</param>
    public RetryAccountingEventHandler(IHostpanelDbContext context, IActivityLogger activity, IClock clock, IMessageBus bus)
    {
        _context = context;
        _activity = activity;
        _clock = clock;
        _bus = bus;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The retry command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or <c>ACCOUNTING_EVENT_NOT_FOUND</c> when no record has the id, or <c>ACCOUNTING_EVENT_NOT_RETRYABLE</c>
    /// when the record has not failed.
    /// </returns>
    public async Task<Result> HandleAsync(RetryAccountingEventCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var record = await _context.AccountingEventRecords.FirstOrDefaultAsync(r => r.Id == cmd.RecordId, ct);
        if (record is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.ACCOUNTING_EVENT_NOT_FOUND);
        }

        if (record.Status != AccountingEventStatus.Failed)
        {
            return Result.FailureCode(HostpanelErrorCodes.ACCOUNTING_EVENT_NOT_RETRYABLE);
        }

        int? clientId = null;
        if (record.InvoiceId is { } invoiceId)
        {
            clientId = await _context.Invoices
                .Where(i => i.Id == invoiceId)
                .Select(i => (int?)i.ClientId)
                .FirstOrDefaultAsync(ct);
        }
        else if (record.CreditNoteId is { } noteId)
        {
            clientId = await _context.CreditNotes
                .Where(n => n.Id == noteId)
                .Select(n => (int?)n.ClientId)
                .FirstOrDefaultAsync(ct);
        }

        record.Retry(_clock.UtcNow);
        await _activity.RecordAsync(
            new ActivityLogEntry(
                clientId,
                $"Retried Accounting Delivery - Record ID: {record.Id}, Plugin: {record.PluginId}, Event: {record.Kind}"),
            ct);
        await _context.SaveChangesAsync(ct);

        // Best effort: the record is saved and due, so the scheduled chain delivers it if this pass never runs.
        await _bus.PublishAsync(new DispatchAccountingEventsNowCommand());
        return Result.Success();
    }
}
