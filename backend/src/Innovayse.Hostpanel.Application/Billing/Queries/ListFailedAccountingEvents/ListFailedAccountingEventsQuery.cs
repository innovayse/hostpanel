using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Billing.Queries.ListFailedAccountingEvents;

/// <summary>Paged query for the accounting event deliveries that failed for good, newest first, for the admin view.</summary>
/// <param name="Page">1-based page number.</param>
/// <param name="PageSize">Items per page; a size outside the shared limit is refused, not clamped.</param>
/// <param name="Search">Optional text the plugin id must contain (case-insensitive); blank lists all.</param>
public sealed record ListFailedAccountingEventsQuery(int Page, int PageSize, string? Search = null) : IListQuery;
