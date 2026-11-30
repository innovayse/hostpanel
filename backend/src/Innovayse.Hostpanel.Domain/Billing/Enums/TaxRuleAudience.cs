namespace Innovayse.Hostpanel.Domain.Billing.Enums;

/// <summary>Which clients a <see cref="TaxRule"/> applies to. A client with a tax identification number is a business, any other client an individual.</summary>
public enum TaxRuleAudience
{
    /// <summary>Every client; the rule a place falls back on when no rule is written for the client's own kind.</summary>
    All = 1,

    /// <summary>Clients with no tax identification number.</summary>
    Individuals = 2,

    /// <summary>Clients that hold a tax identification number.</summary>
    Businesses = 3,
}
