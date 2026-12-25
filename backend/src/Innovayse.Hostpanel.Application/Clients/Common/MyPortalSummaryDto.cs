namespace Innovayse.Hostpanel.Application.Clients.Common;

/// <summary>
/// The counts the client portal's bell and side menu show on every page. A count is
/// <see langword="null"/> when the caller's permissions do not cover its section, so "not yours to
/// see" is never confused with "none".
/// </summary>
/// <param name="UnpaidInvoices">Client-visible invoices still awaiting payment (Unpaid, Overdue or PaymentPending); needs the invoices permission.</param>
/// <param name="Services">Every service of the account; needs the services permission.</param>
/// <param name="ServicesAwaitingSetup">Pending services the client still sets up (not digital, no licence binding); needs the services permission.</param>
/// <param name="Domains">Every domain of the account; needs the domains permission.</param>
/// <param name="DomainsExpiringSoon">Domains whose expiry has passed or falls within the warning window; needs the domains permission.</param>
/// <param name="OpenTickets">Tickets that are not closed; needs the tickets permission.</param>
public sealed record MyPortalSummaryDto(
    int? UnpaidInvoices,
    int? Services,
    int? ServicesAwaitingSetup,
    int? Domains,
    int? DomainsExpiringSoon,
    int? OpenTickets);
