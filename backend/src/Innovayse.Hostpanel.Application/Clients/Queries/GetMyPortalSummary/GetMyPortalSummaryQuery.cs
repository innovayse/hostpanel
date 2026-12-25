namespace Innovayse.Hostpanel.Application.Clients.Queries.GetMyPortalSummary;

/// <summary>
/// Query for the counts the client portal's bell and side menu show on every page: unpaid invoices,
/// services, services waiting for setup, domains, domains close to expiry and open tickets.
/// </summary>
/// <remarks>
/// Carries no account: whose counts are read is resolved inside the handler from the credential, and
/// each count is left out when the caller's permissions do not cover its section.
/// </remarks>
public sealed record GetMyPortalSummaryQuery();
