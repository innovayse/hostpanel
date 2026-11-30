namespace Innovayse.Hostpanel.Application.Reports.Queries.GetRevenueReport;

/// <summary>Query that returns daily income totals within the half-open window [<paramref name="StartDate"/>, <paramref name="EndDate"/>).</summary>
/// <param name="StartDate">Start of the reporting period (inclusive, UTC).</param>
/// <param name="EndDate">End of the reporting period (exclusive, UTC).</param>
/// <param name="Currency">ISO 4217 code of the invoice currency to limit the income to, or <see langword="null"/> for every currency. The amounts are in the base currency either way.</param>
public sealed record GetRevenueReportQuery(DateTimeOffset StartDate, DateTimeOffset EndDate, string? Currency = null);
