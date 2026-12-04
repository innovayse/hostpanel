using Innovayse.Hostpanel.Domain.Orders;
using Innovayse.Hostpanel.Domain.Orders.Enums;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Tests.Orders;

/// <summary>Unit tests for the configurable options an order line carries (<see cref="OrderItemOption"/>).</summary>
public class OrderItemOptionTests
{
    /// <summary>A fixed moment for every order the tests create.</summary>
    private static readonly DateTimeOffset Now = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The options' amounts are added to the line: recurring to both amounts, setup to the first payment only.</summary>
    [Fact]
    public void AddItem_WithOptions_AddsTheirAmountsAndSnapshotsThem()
    {
        var order = NewOrder();

        order.AddItem(3, "VPS", BillingCycle.Monthly, 10m, 10m, domain: null, hostname: "srv1",
            options: [new OrderOptionLine(Backups(), new ProductOptionCharge(2m, 5m))]);

        var item = Assert.Single(order.Items);
        Assert.Equal(17m, item.FirstPaymentAmount);
        Assert.Equal(12m, item.RecurringAmount);
        var option = Assert.Single(item.Options);
        Assert.Equal(2, option.ProductOptionGroupId);
        Assert.Equal(21, option.ProductOptionId);
        Assert.Equal("Backups", option.GroupName);
        Assert.Equal("Daily", option.OptionName);
        Assert.Equal(1, option.Quantity);
        Assert.Equal(2m, option.RecurringAmount);
        Assert.Equal(5m, option.SetupAmount);
    }

    /// <summary>A line with no options keeps its amounts as given.</summary>
    [Fact]
    public void AddItem_WithoutOptions_KeepsTheAmounts()
    {
        var order = NewOrder();

        order.AddItem(3, "Hosting", BillingCycle.Monthly, 10m, 8m, domain: null, hostname: null);

        var item = Assert.Single(order.Items);
        Assert.Equal(10m, item.FirstPaymentAmount);
        Assert.Equal(8m, item.RecurringAmount);
        Assert.Empty(item.Options);
    }

    /// <summary>A domain line carries no product options.</summary>
    [Fact]
    public void AddItem_DomainLineWithOptions_IsRefused()
    {
        var order = NewOrder();

        var ex = Assert.Throws<DomainRuleException>(() => order.AddItem(
            3, "Domain", BillingCycle.Annual, 10m, 10m, "example.com", null, DomainAction.Register, years: 1,
            options: [new OrderOptionLine(Backups(), new ProductOptionCharge(1m, 0m))]));

        Assert.Equal(ProductsErrors.ProductOptionAnswerInvalid, ex.Code);
    }

    /// <summary>A negative option amount never reaches the line.</summary>
    [Fact]
    public void AddItem_NegativeOptionAmount_IsRefused()
    {
        var order = NewOrder();

        Assert.Throws<ArgumentOutOfRangeException>(() => order.AddItem(
            3, "VPS", BillingCycle.Monthly, 10m, 10m, domain: null, hostname: null,
            options: [new OrderOptionLine(Backups(), new ProductOptionCharge(-1m, 0m))]));
    }

    /// <summary>A new order to add lines to.</summary>
    /// <returns>The order.</returns>
    private static Order NewOrder() =>
        Order.Create("ORD-0001", clientId: 1, paymentMethod: "manual", ipAddress: null, currency: "USD", now: Now);

    /// <summary>The daily backups checkbox switched on.</summary>
    /// <returns>The choice.</returns>
    private static ChosenProductOption Backups()
    {
        var group = ProductOptionGroup.Create(3, "Backups", ProductOptionType.Checkbox, false, 0, null, null);
        typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!.SetValue(group, 2);
        var option = group.AddOption("Daily", 1m, ProductOptionPriceType.Fixed, 0m, 0);
        typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!.SetValue(option, 21);
        return group.Answer(new ProductOptionAnswer(2, 21, null, null))!;
    }
}
