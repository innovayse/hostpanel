namespace Innovayse.Hostpanel.Domain.Billing.Enums;

/// <summary>The kind of tax a <see cref="TaxRule"/> charges, shown to staff and on reports; it does not change how the rate is applied.</summary>
public enum TaxType
{
    /// <summary>Value added tax.</summary>
    Vat = 1,

    /// <summary>Goods and services tax.</summary>
    Gst = 2,

    /// <summary>A sales tax charged at the point of sale.</summary>
    SalesTax = 3,

    /// <summary>Any other tax.</summary>
    Other = 4,
}
