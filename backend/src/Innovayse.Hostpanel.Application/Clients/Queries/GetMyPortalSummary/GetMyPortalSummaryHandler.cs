using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Extensions;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Domain.Support.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Clients.Queries.GetMyPortalSummary;

/// <summary>
/// Counts what the client portal's bell and side menu report for the account the caller acts for,
/// each section only when the caller's permissions cover it. Counts only: no list is loaded.
/// </summary>
public sealed class GetMyPortalSummaryHandler
{
    /// <summary>
    /// How many days ahead a domain counts as close to expiry, the window the portal's dashboard and
    /// bell already use (<c>EXPIRY_WARNING_DAYS</c> in the client); a domain already past its date counts too.
    /// </summary>
    private const int ExpiryWarningDays = 45;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the account the caller acts for and the permissions the caller holds on it.</summary>
    private readonly IClientAccess _access;

    /// <summary>Reaches the Products module to tell a digital service, which needs no setup.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Tells the moment the expiry window is counted from.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="access">Resolves the account the caller acts for and the permissions the caller holds on it.</param>
    /// <param name="bus">Reaches the Products module to tell a digital service, which needs no setup.</param>
    /// <param name="clock">Tells the moment the expiry window is counted from.</param>
    public GetMyPortalSummaryHandler(IHostpanelDbContext context, IClientAccess access, IMessageBus bus, IClock clock)
    {
        _context = context;
        _access = access;
        _bus = bus;
        _clock = clock;
    }

    /// <summary>Handles <see cref="GetMyPortalSummaryQuery"/>.</summary>
    /// <param name="query">The query. It names no account: this reads the caller's own.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The counts, each <see langword="null"/> where the caller may not see the section, or
    /// <c>CLIENT_PROFILE_NOT_FOUND</c> when the caller acts for no account.
    /// </returns>
    /// <exception cref="InvalidOperationException">A service names a product that does not exist, so the database is broken.</exception>
    public async Task<Result<MyPortalSummaryDto>> HandleAsync(GetMyPortalSummaryQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var client = await _access.RequireClientIdAsync(ct);
        if (client.IsFailure)
        {
            return Result<MyPortalSummaryDto>.FailureCode(client.ErrorCode!);
        }

        var clientId = client.Value;
        var permissions = await _access.GetCallerPermissionsAsync(ct);

        // EF Core's DbContext is not thread-safe: the sections are counted one after another.
        int? unpaid = null;
        if (permissions.HasFlag(ClientPermission.ViewPayInvoices))
        {
            unpaid = await _context.Invoices.AsNoTracking()
                .Where(Invoice.ClientVisibleFilter)
                .CountAsync(i => i.ClientId == clientId
                    && (i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.Overdue || i.Status == InvoiceStatus.PaymentPending), ct);
        }

        int? services = null;
        int? awaitingSetup = null;
        if (permissions.HasFlag(ClientPermission.ViewProductsServices))
        {
            services = await _context.ClientServices.AsNoTracking().CountAsync(s => s.ClientId == clientId, ct);
            awaitingSetup = await CountAwaitingSetupAsync(clientId, ct);
        }

        int? domains = null;
        int? expiring = null;
        if (permissions.HasFlag(ClientPermission.ViewDomains))
        {
            // A domain with no real date (the year-one sentinel) is never inside the window, as in the portal.
            var horizon = _clock.UtcNow.AddDays(ExpiryWarningDays);
            var noDate = new DateTimeOffset(2, 1, 1, 0, 0, 0, TimeSpan.Zero);
            domains = await _context.Domains.AsNoTracking().CountAsync(d => d.ClientId == clientId, ct);
            expiring = await _context.Domains.AsNoTracking()
                .CountAsync(d => d.ClientId == clientId && d.ExpiresAt > noDate && d.ExpiresAt <= horizon, ct);
        }

        int? openTickets = null;
        if (permissions.HasFlag(ClientPermission.ViewOpenSupportTickets))
        {
            openTickets = await _context.Tickets.AsNoTracking()
                .CountAsync(t => t.ClientId == clientId && t.Status != TicketStatus.Closed, ct);
        }

        return Result<MyPortalSummaryDto>.Success(
            new MyPortalSummaryDto(unpaid, services, awaitingSetup, domains, expiring, openTickets));
    }

    /// <summary>
    /// Counts the Pending services the client still sets up, by the rule the setup use case and the portal
    /// share: a digital service and a licence are delivered without the setup wizard.
    /// </summary>
    /// <param name="clientId">The account the caller acts for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The number of services waiting for setup.</returns>
    private async Task<int> CountAwaitingSetupAsync(int clientId, CancellationToken ct)
    {
        var pendingProductIds = await _context.ClientServices.AsNoTracking()
            .Where(s => s.ClientId == clientId && s.Status == ServiceStatus.Pending && s.LicenceBinding == null)
            .Select(s => s.ProductId)
            .ToListAsync(ct);
        if (pendingProductIds.Count == 0)
        {
            return 0;
        }

        // Products belong to another module: each distinct id is asked through its query once.
        var products = await _bus.GetRequiredProductSummariesByIdAsync(pendingProductIds.Distinct().ToList(), ct);
        return pendingProductIds.Count(id => !products[id].Fulfilment.IsDigital);
    }
}
