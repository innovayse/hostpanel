using Hostpanel.Sdk.Plugins.Accounting;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>
/// Reads billing documents as one accounting plugin receives them: the invoices or credit notes with their lines and
/// transactions, and the billing identity of their clients with that plugin's own client reference. The accounting event
/// dispatcher and the paged host API read through it, so an event and a page carry the same document.
/// </summary>
/// <remarks>
/// Every read is a no-tracking read of the current state. Drafts are never read: a draft is work in progress on the staff
/// side, the same rule <see cref="Invoice.ClientVisibleFilter"/> applies to a client. Of the client only the name, company,
/// tax id, address and billing contact are read, and the sign-in e-mail of its owner: the billing e-mail is the client's
/// billing contact when that is set to an e-mail address, otherwise the owner's address, which its invoices are sent to.
/// </remarks>
public sealed class BillingDocumentReader
{
    /// <summary>The data context the documents and clients are read from.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the clients the documents name.</summary>
    private readonly IBillingClientReader _clients;

    /// <summary>Reads the e-mail address of each client's owner.</summary>
    private readonly IIdentityProvider _identity;

    /// <summary>Computes the receiving plugin's own reference to a client.</summary>
    private readonly IPluginReferences _references;

    /// <summary>Initializes a new instance of the <see cref="BillingDocumentReader"/> class.</summary>
    /// <param name="context">The data context the documents and clients are read from.</param>
    /// <param name="clients">Reads the clients the documents name.</param>
    /// <param name="identity">Reads the e-mail address of each client's owner.</param>
    /// <param name="references">Computes the receiving plugin's own reference to a client.</param>
    public BillingDocumentReader(
        IHostpanelDbContext context, IBillingClientReader clients, IIdentityProvider identity, IPluginReferences references)
    {
        _context = context;
        _clients = clients;
        _identity = identity;
        _references = references;
    }

    /// <summary>Reads one invoice.</summary>
    /// <param name="pluginId">The plugin the document is read for; its client reference goes into the party.</param>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The document, or <see langword="null"/> when the invoice is gone or is a draft.</returns>
    public async Task<BillingDocument?> FindInvoiceAsync(string pluginId, int invoiceId, CancellationToken ct)
    {
        var invoices = await InvoicesQuery().Where(i => i.Id == invoiceId).ToListAsync(ct);
        return (await BuildInvoicesAsync(pluginId, invoices, ct)).SingleOrDefault();
    }

    /// <summary>Reads one credit note.</summary>
    /// <param name="pluginId">The plugin the document is read for.</param>
    /// <param name="creditNoteId">The credit note.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The document, or <see langword="null"/> when the note is gone or is a draft.</returns>
    public async Task<BillingDocument?> FindCreditNoteAsync(string pluginId, int creditNoteId, CancellationToken ct)
    {
        var notes = await CreditNotesQuery().Where(n => n.Id == creditNoteId).ToListAsync(ct);
        return (await BuildCreditNotesAsync(pluginId, notes, ct)).SingleOrDefault();
    }

    /// <summary>
    /// Reads one page of documents, ordered by id, after the cursor's position, changed at or after
    /// <see cref="BillingDocumentQuery.ChangedSince"/> and, when <see cref="BillingDocumentQuery.ClientId"/> is set, of that
    /// client only.
    /// </summary>
    /// <param name="pluginId">The plugin the documents are read for.</param>
    /// <param name="query">The query; its page size and cursor are already checked by the caller.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, with the cursor of the next one when there are more documents.</returns>
    /// <exception cref="ArgumentException">The cursor is malformed or bound to another query.</exception>
    public async Task<BillingDocumentPage> ReadPageAsync(string pluginId, BillingDocumentQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var afterId = BillingDocumentCursor.Parse(query);

        // One more than the page is read, to know without a count whether another page follows.
        IReadOnlyList<BillingDocument> documents;
        if (query.Kind == BillingDocumentKind.CreditNote)
        {
            var notes = CreditNotesQuery().Where(n => n.Id > afterId);
            if (query.ClientId is { } noteClientId)
            {
                notes = notes.Where(n => n.ClientId == noteClientId);
            }

            if (query.ChangedSince is { } since)
            {
                var utc = since.ToUniversalTime();
                notes = notes.Where(n => n.UpdatedAt >= utc);
            }

            documents = await BuildCreditNotesAsync(
                pluginId, await notes.OrderBy(n => n.Id).Take(query.PageSize + 1).ToListAsync(ct), ct);
        }
        else
        {
            var invoices = InvoicesQuery().Where(i => i.Id > afterId);
            if (query.ClientId is { } invoiceClientId)
            {
                invoices = invoices.Where(i => i.ClientId == invoiceClientId);
            }

            if (query.ChangedSince is { } since)
            {
                var utc = since.ToUniversalTime();
                invoices = invoices.Where(i => i.UpdatedAt >= utc);
            }

            documents = await BuildInvoicesAsync(
                pluginId, await invoices.OrderBy(i => i.Id).Take(query.PageSize + 1).ToListAsync(ct), ct);
        }

        if (documents.Count <= query.PageSize)
        {
            return new BillingDocumentPage(documents, null);
        }

        var page = documents.Take(query.PageSize).ToList();
        return new BillingDocumentPage(page, BillingDocumentCursor.Create(query, page[^1].DocumentId));
    }

    /// <summary>The issued invoices with their lines and transactions, read without tracking.</summary>
    /// <returns>The query.</returns>
    private IQueryable<Invoice> InvoicesQuery() =>
        _context.Invoices
            .AsNoTracking()
            .Include(i => i.Items)
            .Include(i => i.Transactions)
            .Where(Invoice.ClientVisibleFilter);

    /// <summary>The issued credit notes with their lines, read without tracking.</summary>
    /// <returns>The query.</returns>
    private IQueryable<CreditNote> CreditNotesQuery() =>
        _context.CreditNotes
            .AsNoTracking()
            .Include(n => n.Items)
            .Where(n => n.Status != CreditNoteStatus.Draft);

    /// <summary>Builds the documents of invoices, in the order given.</summary>
    /// <param name="pluginId">The plugin the documents are read for.</param>
    /// <param name="invoices">The invoices, with their lines and transactions.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The documents.</returns>
    private async Task<IReadOnlyList<BillingDocument>> BuildInvoicesAsync(
        string pluginId, IReadOnlyList<Invoice> invoices, CancellationToken ct)
    {
        if (invoices.Count == 0)
        {
            return [];
        }

        var parties = await PartiesAsync(pluginId, invoices.Select(i => i.ClientId), ct);
        var refundNotes = await RefundNotesAsync(invoices, ct);
        return invoices
            .Select(i => BillingDocumentBuilder.Invoice(i, parties[i.ClientId], refundNotes))
            .ToList();
    }

    /// <summary>Builds the documents of credit notes, in the order given.</summary>
    /// <param name="pluginId">The plugin the documents are read for.</param>
    /// <param name="notes">The notes, with their lines.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The documents.</returns>
    private async Task<IReadOnlyList<BillingDocument>> BuildCreditNotesAsync(
        string pluginId, IReadOnlyList<CreditNote> notes, CancellationToken ct)
    {
        if (notes.Count == 0)
        {
            return [];
        }

        var parties = await PartiesAsync(pluginId, notes.Select(n => n.ClientId), ct);
        return notes
            .Select(n => BillingDocumentBuilder.CreditNote(n, parties[n.ClientId]))
            .ToList();
    }

    /// <summary>
    /// Finds the credit note issued for each refund transaction of the invoices: a gateway refund note of the same invoice
    /// whose refund reference is the transaction's reference, with the net and tax parts the note shows.
    /// </summary>
    /// <param name="invoices">The invoices, with their transactions.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The note keyed by the refund transaction id; empty when none matches.</returns>
    private async Task<IReadOnlyDictionary<int, BillingRefundNote>> RefundNotesAsync(IReadOnlyList<Invoice> invoices, CancellationToken ct)
    {
        var refunds = invoices
            .SelectMany(i => i.Transactions)
            .Where(t => t.Type == InvoiceTransactionType.Refund && !string.IsNullOrEmpty(t.TransactionId))
            .ToList();
        if (refunds.Count == 0)
        {
            return new Dictionary<int, BillingRefundNote>();
        }

        var invoiceIds = refunds.Select(t => t.InvoiceId).Distinct().ToList();
        var notes = await _context.CreditNotes
            .AsNoTracking()
            .Where(n => invoiceIds.Contains(n.InvoiceId)
                && n.Method == CreditNoteMethod.GatewayRefund
                && n.Status != CreditNoteStatus.Draft
                && n.RefundReference != null)
            .Select(n => new { n.Id, n.InvoiceId, n.RefundReference, n.SubTotal, n.Tax, n.Total })
            .ToListAsync(ct);

        var map = new Dictionary<int, BillingRefundNote>();
        foreach (var refund in refunds)
        {
            var note = notes.FirstOrDefault(n => n.InvoiceId == refund.InvoiceId && n.RefundReference == refund.TransactionId);
            if (note is not null)
            {
                map[refund.Id] = new BillingRefundNote(note.Id, note.SubTotal, note.Tax, note.Total);
            }
        }

        return map;
    }

    /// <summary>Reads the billing identity of each client, with the plugin's own reference to it.</summary>
    /// <param name="pluginId">The plugin the parties are built for.</param>
    /// <param name="clientIds">The clients.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The party of every client, keyed by client id.</returns>
    /// <exception cref="InvalidOperationException">A document names a client that does not exist.</exception>
    private async Task<IReadOnlyDictionary<int, BillingParty>> PartiesAsync(
        string pluginId, IEnumerable<int> clientIds, CancellationToken ct)
    {
        var ids = clientIds.Distinct().ToList();
        var clients = await _clients.FindAsync(ids, ct);
        var accounts = await _identity.GetAccountsBySubjectsAsync(
            clients.Select(c => c.UserId).Where(u => !string.IsNullOrEmpty(u)).Distinct().ToList(), ct);

        var parties = new Dictionary<int, BillingParty>();
        foreach (var client in clients)
        {
            var ownerEmail = accounts.TryGetValue(client.UserId, out var account) ? account.Email : null;
            var email = BillingDocumentBuilder.BillingEmailOf(client.BillingContact, ownerEmail);
            parties[client.Id] = BillingDocumentBuilder.Party(client, _references.ForClient(pluginId, client.Id), email);
        }

        var missing = ids.Where(id => !parties.ContainsKey(id)).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"Billing documents name clients that do not exist: {string.Join(", ", missing)}.");
        }

        return parties;
    }
}
