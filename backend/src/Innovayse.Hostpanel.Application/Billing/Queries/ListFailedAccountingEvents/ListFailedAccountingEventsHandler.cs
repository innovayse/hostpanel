using Innovayse.Hostpanel.Application.Common.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Shared.Extensions;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Billing.Queries.ListFailedAccountingEvents;

/// <summary>
/// Handles <see cref="ListFailedAccountingEventsQuery"/>: the records that used every attempt and now hold back the later
/// events of their document, so an administrator sees them and can retry them.
/// </summary>
public sealed class ListFailedAccountingEventsHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    public ListFailedAccountingEventsHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The page and search.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, newest first.</returns>
    public async Task<Result<PaginatedList<FailedAccountingEventDto>>> HandleAsync(
        ListFailedAccountingEventsQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var failed = _context.AccountingEventRecords
            .AsNoTracking()
            .Where(r => r.Status == AccountingEventStatus.Failed)
            .Search(query.Search, r => r.PluginId)
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id);

        var totalCount = await failed.CountAsync(ct);
        var page = await failed.Paginate(query.Page, query.PageSize).ToListAsync(ct);
        var items = page
            .Select(r => new FailedAccountingEventDto(
                r.Id,
                r.PluginId,
                r.Kind.ToString(),
                r.SubjectInvoiceId,
                r.SubjectCreditNoteId,
                r.SubjectTransactionId,
                r.IsDocumentDeleted,
                r.Attempts,
                r.LastErrorCode,
                r.CreatedAt))
            .ToList();

        return Result<PaginatedList<FailedAccountingEventDto>>.Success(
            new PaginatedList<FailedAccountingEventDto>(items, totalCount, query.Page, query.PageSize));
    }
}
