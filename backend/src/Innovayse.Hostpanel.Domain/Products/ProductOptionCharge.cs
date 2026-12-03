namespace Innovayse.Hostpanel.Domain.Products;

/// <summary>What one chosen option costs on an order line, in the currency the order bills in.</summary>
/// <param name="Recurring">Added to the line's price every billing cycle, the first one included.</param>
/// <param name="Setup">Charged once, with the first payment only.</param>
public readonly record struct ProductOptionCharge(decimal Recurring, decimal Setup);
