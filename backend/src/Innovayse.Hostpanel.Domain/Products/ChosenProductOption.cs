using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Products;

/// <summary>
/// One configurable option a client chose for an ordered product, checked against its group and snapshotted with
/// the names and prices it had at that moment, so a later change to the catalogue does not change what was sold.
/// </summary>
/// <remarks>
/// Built only by <see cref="ProductOptionGroup.Answer"/>. The modifiers keep the catalogue's convention (see
/// <see cref="ProductOption"/>): a <see cref="ProductOptionPriceType.Fixed"/> recurring modifier is an amount a month
/// in the base currency, times <see cref="Quantity"/>, and its setup modifier a one-off amount times the quantity; a
/// <see cref="ProductOptionPriceType.Percentage"/> modifier is a share of the product's price for the chosen cycle,
/// times the quantity.
/// </remarks>
public sealed class ChosenProductOption : ValueObject
{
    /// <summary>The longest text value a client may type for a text group.</summary>
    public const int TextMaxLength = 255;

    /// <summary>Initializes the snapshot. Called by <see cref="ProductOptionGroup.Answer"/> only.</summary>
    /// <param name="group">The group answered.</param>
    /// <param name="option">The chosen option, or <see langword="null"/> for a quantity or text group that holds none.</param>
    /// <param name="quantity">How many units are taken; 1 for every type but a quantity group.</param>
    /// <param name="text">The typed value of a text group; otherwise <see langword="null"/>.</param>
    internal ChosenProductOption(ProductOptionGroup group, ProductOption? option, int quantity, string? text)
    {
        GroupId = group.Id;
        GroupName = group.Name;
        Type = group.Type;
        OptionId = option?.Id;
        OptionName = option?.Name;
        Quantity = quantity;
        Text = text;
        PriceModifier = option?.PriceModifier ?? 0m;
        SetupFeeModifier = option?.SetupFeeModifier ?? 0m;
        PriceType = option?.PriceType ?? ProductOptionPriceType.Fixed;
    }

    /// <summary>Gets the group answered.</summary>
    public int GroupId { get; }

    /// <summary>Gets the group's question at ordering time.</summary>
    public string GroupName { get; }

    /// <summary>Gets how the group was answered.</summary>
    public ProductOptionType Type { get; }

    /// <summary>Gets the chosen option, or <see langword="null"/> for a quantity or text group that holds none.</summary>
    public int? OptionId { get; }

    /// <summary>Gets the chosen option's name at ordering time, or <see langword="null"/> when there is no option.</summary>
    public string? OptionName { get; }

    /// <summary>Gets how many units are taken: the amount entered for a quantity group, 1 for every other type.</summary>
    public int Quantity { get; }

    /// <summary>Gets the value typed for a text group; <see langword="null"/> for every other type.</summary>
    public string? Text { get; }

    /// <summary>Gets the recurring modifier at ordering time.</summary>
    public decimal PriceModifier { get; }

    /// <summary>Gets the setup fee modifier at ordering time.</summary>
    public decimal SetupFeeModifier { get; }

    /// <summary>Gets how the modifiers are read.</summary>
    public ProductOptionPriceType PriceType { get; }

    /// <summary>Gets the value shown for the choice: the typed text, else the option's name.</summary>
    public string Value => Text ?? OptionName ?? string.Empty;

    /// <summary>Prices the choice for one order line.</summary>
    /// <param name="cyclePrice">The product's list price for <paramref name="cycle"/>, in <paramref name="orderCurrency"/>.</param>
    /// <param name="cycle">The billing cycle ordered.</param>
    /// <param name="baseCurrency">The platform's base currency, which a fixed modifier is stated in.</param>
    /// <param name="orderCurrency">The currency the order bills in.</param>
    /// <returns>The recurring and setup amounts, each rounded to <paramref name="orderCurrency"/>'s decimals.</returns>
    /// <exception cref="ArgumentNullException">A currency is missing.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The cycle price is negative.</exception>
    public ProductOptionCharge Price(decimal cyclePrice, BillingCycle cycle, Currency baseCurrency, Currency orderCurrency)
    {
        ArgumentNullException.ThrowIfNull(baseCurrency);
        ArgumentNullException.ThrowIfNull(orderCurrency);
        ArgumentOutOfRangeException.ThrowIfNegative(cyclePrice);

        if (PriceType == ProductOptionPriceType.Percentage)
        {
            var share = cyclePrice / 100m;
            return new ProductOptionCharge(
                orderCurrency.Round(share * PriceModifier * Quantity),
                orderCurrency.Round(share * SetupFeeModifier * Quantity));
        }

        var months = RenewalPeriod.MonthsIn(cycle);
        return new ProductOptionCharge(
            baseCurrency.ConvertTo(PriceModifier * months * Quantity, orderCurrency),
            baseCurrency.ConvertTo(SetupFeeModifier * Quantity, orderCurrency));
    }

    /// <inheritdoc />
    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return GroupId;
        yield return OptionId;
        yield return Quantity;
        yield return Text;
        yield return PriceModifier;
        yield return SetupFeeModifier;
        yield return PriceType;
    }
}
