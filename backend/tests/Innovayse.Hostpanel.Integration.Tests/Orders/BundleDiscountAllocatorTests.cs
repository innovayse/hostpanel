using Innovayse.Hostpanel.Application.Orders.Common;
using Innovayse.Hostpanel.Application.Orders.Extensions;
using Innovayse.Hostpanel.Domain.Orders;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Integration.Tests.Orders;

/// <summary>
/// How <see cref="BundleDiscountAllocator"/> spreads a bundle's discount over an order's lines, without a
/// database: a percentage off every price, a fixed amount in proportion to the prices with cumulative
/// rounding so the shares add up exactly, never below zero and never more than the subtotal.
/// </summary>
public sealed class BundleDiscountAllocatorTests
{
    /// <summary>A discount type of none leaves every price as it was.</summary>
    [Fact]
    public void None_LeavesThePricesUnchanged()
    {
        var result = BundleDiscountAllocator.Allocate([19.99m, 5m], BundleDiscountType.None, 0m, "USD");

        result.Should().Equal(19.99m, 5m);
    }

    /// <summary>A percentage comes off every price and is rounded to the currency's minor unit.</summary>
    [Fact]
    public void Percentage_TakesThePercentOffEveryPrice()
    {
        var result = BundleDiscountAllocator.Allocate([100m, 50m, 19.99m], BundleDiscountType.Percentage, 10m, "USD");

        result.Should().Equal(90m, 45m, 17.99m);
    }

    /// <summary>A hundred percent makes every line free, never negative.</summary>
    [Fact]
    public void Percentage_OfAHundred_MakesEveryLineFree()
    {
        var result = BundleDiscountAllocator.Allocate([12.5m, 7m], BundleDiscountType.Percentage, 100m, "USD");

        result.Should().Equal(0m, 0m);
    }

    /// <summary>A fixed amount is split in proportion to the prices.</summary>
    [Fact]
    public void Fixed_IsSplitInProportionToThePrices()
    {
        var result = BundleDiscountAllocator.Allocate([30m, 20m, 50m], BundleDiscountType.Fixed, 10m, "USD");

        result.Should().Equal(27m, 18m, 45m);
    }

    /// <summary>Cumulative rounding spreads the remainder, so the shares add up to the amount exactly.</summary>
    [Fact]
    public void Fixed_SpreadsTheRoundingRemainderWithCumulativeRounding()
    {
        var result = BundleDiscountAllocator.Allocate([10m, 10m, 10m], BundleDiscountType.Fixed, 10m, "USD");

        result.Should().Equal(6.67m, 6.66m, 6.67m);
        (30m - result.Sum()).Should().Be(10m);
    }

    /// <summary>
    /// Over four or more lines the shares sum exactly to the amount and no line goes below zero, however the cents
    /// fall, including lines too cheap to carry a whole cent of the discount.
    /// </summary>
    [Fact]
    public void Fixed_OverManyLines_SumsExactlyAndLeavesNoLineBelowZero()
    {
        decimal[] prices = [0.01m, 3.33m, 0.02m, 7.77m, 0.01m, 19.99m];
        var subtotal = prices.Sum();

        var result = BundleDiscountAllocator.Allocate(prices, BundleDiscountType.Fixed, 7.77m, "USD");

        result.Should().HaveCount(prices.Length);
        result.Should().OnlyContain(price => price >= 0m);
        result.Zip(prices, (after, before) => before - after).Should().OnlyContain(share => share >= 0m);
        (subtotal - result.Sum()).Should().Be(7.77m);
    }

    /// <summary>A percentage over four lines rounds each price to the minor unit and leaves none below zero.</summary>
    [Fact]
    public void Percentage_OverManyLines_RoundsEachPriceAndLeavesNoneBelowZero()
    {
        var result = BundleDiscountAllocator.Allocate(
            [0.01m, 3.33m, 7.77m, 19.99m, 100m], BundleDiscountType.Percentage, 33m, "USD");

        result.Should().Equal(0.01m, 2.23m, 5.21m, 13.39m, 67m);
        result.Should().OnlyContain(price => price >= 0m);
    }

    /// <summary>A currency with no minor unit is rounded to whole units, the remainder still on the last line.</summary>
    [Fact]
    public void Fixed_InACurrencyWithoutMinorUnits_RoundsToWholeUnits()
    {
        var result = BundleDiscountAllocator.Allocate([100m, 100m, 100m], BundleDiscountType.Fixed, 100m, "JPY");

        result.Should().Equal(67m, 66m, 67m);
    }

    /// <summary>A fixed amount larger than the subtotal is capped at it: every line is free, none negative.</summary>
    [Fact]
    public void Fixed_LargerThanTheSubtotal_IsCappedAtTheSubtotal()
    {
        var result = BundleDiscountAllocator.Allocate([10m, 5m], BundleDiscountType.Fixed, 100m, "USD");

        result.Should().Equal(0m, 0m);
    }

    /// <summary>A fixed amount of zero, and an order with nothing to discount, change nothing.</summary>
    [Fact]
    public void Fixed_OfZero_OrOverNoCharge_ChangesNothing()
    {
        BundleDiscountAllocator.Allocate([10m, 5m], BundleDiscountType.Fixed, 0m, "USD").Should().Equal(10m, 5m);
        BundleDiscountAllocator.Allocate([0m, 0m], BundleDiscountType.Fixed, 10m, "USD").Should().Equal(0m, 0m);
        BundleDiscountAllocator.Allocate([], BundleDiscountType.Fixed, 10m, "USD").Should().BeEmpty();
    }

    /// <summary>
    /// Whatever the prices and the amount, no line goes below zero and the discount taken is the amount, or the
    /// subtotal when the amount is larger, exactly.
    /// </summary>
    /// <param name="amount">The fixed discount.</param>
    /// <param name="prices">The line prices.</param>
    [Theory]
    [InlineData(1000, new[] { 1.0, 1000.0 })]
    [InlineData(0.01, new[] { 3.33, 3.33, 3.34 })]
    [InlineData(7.77, new[] { 0.01, 0.01, 9.99 })]
    [InlineData(5.0, new[] { 2.5, 2.5 })]
    public void Fixed_NeverDrivesALineBelowZero_AndTakesTheAmountOrTheSubtotal(double amount, double[] prices)
    {
        var decimals = prices.Select(p => (decimal)p).ToList();
        var subtotal = decimals.Sum();

        var result = BundleDiscountAllocator.Allocate(decimals, BundleDiscountType.Fixed, (decimal)amount, "USD");

        result.Should().OnlyContain(price => price >= 0m);
        var taken = subtotal - result.Sum();
        taken.Should().Be(Math.Min((decimal)amount, subtotal));
    }

    /// <summary>A percentage comes off the price and off every option's recurring amount and setup fee.</summary>
    [Fact]
    public void Lines_Percentage_DiscountsThePriceAndTheOptions()
    {
        var result = BundleDiscountAllocator.AllocateLines(
            [Line(100m, (20m, 10m), (5m, 0m)), Line(50m)], BundleDiscountType.Percentage, 10m, "USD");

        result[0].Price.Should().Be(90m);
        result[0].ChosenOptions.Select(o => o.Charge).Should().Equal(new ProductOptionCharge(18m, 9m), new ProductOptionCharge(4.5m, 0m));
        result[1].Price.Should().Be(45m);
    }

    /// <summary>A fixed amount is split in proportion over the prices and the options together, summing exactly.</summary>
    [Fact]
    public void Lines_Fixed_SpreadsOverThePricesAndTheOptionsExactly()
    {
        var lines = new[] { Line(10m, (10m, 10m)), Line(10m) };

        var result = BundleDiscountAllocator.AllocateLines(lines, BundleDiscountType.Fixed, 10m, "USD");

        // 10 off 40 across 10 / 10 / 10 / 10: a quarter of the discount each, 2.50.
        result[0].Price.Should().Be(7.5m);
        result[0].ChosenOptions.Single().Charge.Should().Be(new ProductOptionCharge(7.5m, 7.5m));
        result[1].Price.Should().Be(7.5m);
        Total(result).Should().Be(Total(lines) - 10m);
    }

    /// <summary>Whatever the cents, no charge goes below zero, an amount over the total frees everything, and the rest is untouched.</summary>
    [Fact]
    public void Lines_Fixed_NeverGoesNegative_AndIsCappedAtTheTotal()
    {
        var lines = new[] { Line(0.01m, (0.01m, 0m), (3.33m, 0.02m)), Line(7.77m, (0m, 1.5m)) };

        var partial = BundleDiscountAllocator.AllocateLines(lines, BundleDiscountType.Fixed, 7.77m, "USD");
        var capped = BundleDiscountAllocator.AllocateLines(lines, BundleDiscountType.Fixed, 1000m, "USD");

        Charges(partial).Should().OnlyContain(c => c >= 0m);
        Total(partial).Should().Be(Total(lines) - 7.77m);
        Charges(capped).Should().OnlyContain(c => c == 0m);
        partial.Select(l => l.ProductName).Should().Equal(lines.Select(l => l.ProductName));
        partial[1].ChosenOptions.Single().Choice.Should().Be(lines[1].ChosenOptions.Single().Choice);
    }

    /// <summary>A bundle without a discount hands the lines back as they were.</summary>
    [Fact]
    public void Lines_None_LeavesTheLinesUnchanged()
    {
        var lines = new[] { Line(10m, (2m, 1m)) };

        var result = BundleDiscountAllocator.AllocateLines(lines, BundleDiscountType.None, 0m, "USD");

        Total(result).Should().Be(13m);
        result[0].ChosenOptions.Single().Charge.Should().Be(new ProductOptionCharge(2m, 1m));
    }

    /// <summary>The group's percent stays on the line, the invoice rows keep one percent and the option rows are not discounted again.</summary>
    [Fact]
    public void Lines_KeepTheGroupPercent_AndTheInvoiceRowsCarryTheDiscountedAmounts()
    {
        var line = Line(100m, (20m, 10m)) with { DiscountPercent = 10m };

        var discounted = BundleDiscountAllocator.AllocateLines([line], BundleDiscountType.Percentage, 50m, "USD")[0];
        var rows = discounted.ToInvoiceItems(null).ToList();

        discounted.DiscountPercent.Should().Be(10m);
        rows.Select(r => r.UnitPrice).Should().Equal(50m, 10m, 5m);
        rows.Select(r => r.DiscountPercent).Should().OnlyContain(p => p == 10m);
    }

    /// <summary>A discount type the allocator does not know is refused rather than ignored.</summary>
    [Fact]
    public void UndefinedType_IsRefused()
    {
        var act = () => BundleDiscountAllocator.Allocate([1m], (BundleDiscountType)99, 1m, "USD");

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>Builds a priced product line carrying options with the given recurring and setup charges.</summary>
    /// <param name="price">The product's price.</param>
    /// <param name="options">The recurring and setup charge of each chosen option.</param>
    /// <returns>The line.</returns>
    private static PricedOrderLine Line(decimal price, params (decimal Recurring, decimal Setup)[] options)
    {
        var group = ProductOptionGroup.Create(3, "Backups", ProductOptionType.Checkbox, false, 0, null, null);
        typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!.SetValue(group, 2);
        var option = group.AddOption("Daily", 1m, ProductOptionPriceType.Fixed, 0m, 0);
        typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!.SetValue(option, 21);
        var choice = group.Answer(new ProductOptionAnswer(2, 21, null, null))!;

        return new PricedOrderLine(
            new PlaceOrderItemDto(1, BillingCycle.Monthly, null, null),
            "Hosting",
            price,
            null,
            Options: options.Select(o => new OrderOptionLine(choice, new ProductOptionCharge(o.Recurring, o.Setup))).ToList());
    }

    /// <summary>Everything the lines charge: prices, option recurring amounts and setup fees.</summary>
    /// <param name="lines">The lines.</param>
    /// <returns>The sum.</returns>
    private static decimal Total(IEnumerable<PricedOrderLine> lines) => lines.Sum(l => l.Total);

    /// <summary>Every single charge of the lines.</summary>
    /// <param name="lines">The lines.</param>
    /// <returns>The prices and each option's recurring and setup amounts.</returns>
    private static IEnumerable<decimal> Charges(IEnumerable<PricedOrderLine> lines)
        => lines.SelectMany(l => l.ChosenOptions.SelectMany(o => new[] { o.Charge.Recurring, o.Charge.Setup }).Append(l.Price));
}
