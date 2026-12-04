using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// Keeps the accounting event records of billing documents a save is about to delete, in that same save: each record keeps
/// its ids and, until delivered, a snapshot of the document as its plugin would read it
/// (<see cref="AccountingEventRecord.KeepForDeletedDocument"/>). So deleting a cancelled invoice never drops the voided
/// event a ledger is still owed. The persistence interceptor calls it before the delete is written.
/// </summary>
/// <remarks>
/// The snapshot is read from the database, which still holds the document as last saved. A document that has records but
/// can no longer be read (a draft) is refused with an exception, so the delete fails instead of losing an event.
/// </remarks>
public sealed class DeletedBillingDocumentKeeper
{
    /// <summary>The data context the records are loaded through; the same one that saves the delete.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the documents as each plugin receives them.</summary>
    private readonly BillingDocumentReader _documents;

    /// <summary>Initializes a new instance of the <see cref="DeletedBillingDocumentKeeper"/> class.</summary>
    /// <param name="context">The data context that saves the delete.</param>
    /// <param name="documents">Reads the documents as each plugin receives them.</param>
    public DeletedBillingDocumentKeeper(IHostpanelDbContext context, BillingDocumentReader documents)
    {
        _context = context;
        _documents = documents;
    }

    /// <summary>Keeps every record of the invoices and credit notes the save deletes.</summary>
    /// <param name="invoiceIds">The invoices being deleted.</param>
    /// <param name="creditNoteIds">The credit notes being deleted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the records are kept (tracked, not yet saved).</returns>
    /// <exception cref="InvalidOperationException">A record not yet delivered names a document that cannot be read.</exception>
    public async Task KeepAsync(IReadOnlyCollection<int> invoiceIds, IReadOnlyCollection<int> creditNoteIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(invoiceIds);
        ArgumentNullException.ThrowIfNull(creditNoteIds);
        if (invoiceIds.Count == 0 && creditNoteIds.Count == 0)
        {
            return;
        }

        var records = await _context.AccountingEventRecords
            .Where(r => (r.InvoiceId != null && invoiceIds.Contains(r.InvoiceId.Value))
                || (r.CreditNoteId != null && creditNoteIds.Contains(r.CreditNoteId.Value)))
            .OrderBy(r => r.Id)
            .ToListAsync(ct);

        // One snapshot per plugin and document: the party carries the plugin's own client reference.
        var snapshots = new Dictionary<(string PluginId, bool IsNote, int DocumentId), string>();
        foreach (var record in records)
        {
            if (record.Status == AccountingEventStatus.Done)
            {
                record.KeepForDeletedDocument(null);
                continue;
            }

            var isNote = record.CreditNoteId is not null;
            var documentId = record.CreditNoteId ?? record.InvoiceId!.Value;
            var key = (record.PluginId, isNote, documentId);
            if (!snapshots.TryGetValue(key, out var snapshot))
            {
                var document = isNote
                    ? await _documents.FindCreditNoteAsync(record.PluginId, documentId, ct)
                    : await _documents.FindInvoiceAsync(record.PluginId, documentId, ct);
                if (document is null)
                {
                    throw new InvalidOperationException(
                        $"Accounting event record {record.Id} is not delivered and its document cannot be read; the delete is refused.");
                }

                snapshot = BillingDocumentSnapshot.Serialize(document);
                snapshots[key] = snapshot;
            }

            record.KeepForDeletedDocument(snapshot);
        }
    }
}
