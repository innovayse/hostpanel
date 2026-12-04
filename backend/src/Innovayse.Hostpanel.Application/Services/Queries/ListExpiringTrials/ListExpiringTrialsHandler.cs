using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Extensions;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Extensions;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Services.Queries.ListExpiringTrials;

/// <summary>
/// Handles <see cref="ListExpiringTrialsQuery"/>: one page of the running trials that end inside the window, with
/// product and client names.
/// </summary>
public sealed class ListExpiringTrialsHandler
{
    /// <summary>How far ahead a trial's end counts as soon.</summary>
    private const int WindowDays = 7;

    /// <summary>The module's data context the services are read from.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The bus the product and client name queries are dispatched through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>The clock the window and the days left are counted from.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context the services are read from.</param>
    /// <param name="bus">The bus the product and client name queries are dispatched through.</param>
    /// <param name="clock">The clock the window and the days left are counted from.</param>
    public ListExpiringTrialsHandler(IHostpanelDbContext context, IMessageBus bus, IClock clock)
    {
        _context = context;
        _bus = bus;
        _clock = clock;
    }

    /// <summary>Lists the page.</summary>
    /// <param name="query">The page.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, always: an out-of-range page answers an empty page.</returns>
    /// <exception cref="InvalidOperationException">A service names a product or a client that does not exist, so the database is broken.</exception>
    public async Task<Result<PaginatedList<ExpiringTrialDto>>> HandleAsync(ListExpiringTrialsQuery query, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var until = now.AddDays(WindowDays);

        // A trial past its end that the daily run has not processed yet is included: it is the most urgent one.
        var expiring = _context.ClientServices.AsNoTracking()
            .Where(s => s.TrialStatus == TrialStatus.Active && s.TrialEndsAt != null && s.TrialEndsAt <= until);

        var total = await expiring.CountAsync(ct);
        var services = await expiring
            .OrderBy(s => s.TrialEndsAt).ThenBy(s => s.Id)
            .Paginate(query.Page, query.PageSize)
            .ToListAsync(ct);

        // FK_ClientServices_Products_ProductId and FK_ClientServices_Clients_ClientId keep both alive.
        var products = await _bus.GetRequiredProductSummariesByIdAsync(services.Select(s => s.ProductId).Distinct().ToList(), ct);
        var clients = await _bus.GetRequiredClientBriefsByIdAsync(services.Select(s => s.ClientId).Distinct().ToList(), ct);

        var items = services
            .Select(s => new ExpiringTrialDto(
                s.Id, s.ClientId, clients[s.ClientId].FullName, products[s.ProductId].Name, s.Domain,
                s.TrialEndsAt!.Value, s.TrialDaysLeft(now) ?? 0))
            .ToList();

        return Result<PaginatedList<ExpiringTrialDto>>.Success(
            new PaginatedList<ExpiringTrialDto>(items, total, query.Page, query.PageSize));
    }
}
