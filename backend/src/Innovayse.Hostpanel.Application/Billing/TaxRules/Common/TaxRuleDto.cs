using Innovayse.Hostpanel.Domain.Billing.Enums;

namespace Innovayse.Hostpanel.Application.Billing.TaxRules.Common;

/// <summary>A tax rule as staff see it.</summary>
/// <param name="Id">Rule primary key.</param>
/// <param name="Name">The display name.</param>
/// <param name="Country">The ISO 3166-1 alpha-2 country code, upper case; null for the default rule that covers every country no other rule matches.</param>
/// <param name="Region">The region the rule is limited to, or null for a country-wide rule.</param>
/// <param name="RatePercent">The tax rate in percent, from 0 to 100.</param>
/// <param name="IsEnabled">Whether new invoices use the rule.</param>
/// <param name="Type">The kind of tax the rule charges: <c>Vat</c>, <c>Gst</c>, <c>SalesTax</c> or <c>Other</c>.</param>
/// <param name="AppliesTo">Which clients the rule applies to: <c>All</c>, <c>Individuals</c> or <c>Businesses</c>.</param>
public sealed record TaxRuleDto(
    int Id,
    string Name,
    string? Country,
    string? Region,
    decimal RatePercent,
    bool IsEnabled,
    TaxType Type,
    TaxRuleAudience AppliesTo);
