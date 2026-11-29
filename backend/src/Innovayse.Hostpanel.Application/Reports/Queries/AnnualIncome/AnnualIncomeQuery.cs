namespace Innovayse.Hostpanel.Application.Reports.Queries.AnnualIncome;

/// <summary>Query for the Annual Income report.</summary>
/// <param name="Year">The year to report on, or <see langword="null"/> for the current UTC year.</param>
/// <param name="Currency">ISO 4217 code of the invoice currency to limit the income to, or <see langword="null"/> for every currency. The amounts are in the base currency either way.</param>
public sealed record AnnualIncomeQuery(int? Year = null, string? Currency = null);
