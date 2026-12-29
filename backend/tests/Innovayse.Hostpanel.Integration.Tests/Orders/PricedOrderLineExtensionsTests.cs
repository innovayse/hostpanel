using Innovayse.Hostpanel.Application.Orders.Common;
using Innovayse.Hostpanel.Application.Orders.Extensions;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Orders;
using Innovayse.Hostpanel.Domain.Orders.Enums;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Orders;

/// <summary>How <see cref="PricedOrderLineExtensions.Describe"/> words an order line for the invoice, without a database.</summary>
public sealed class PricedOrderLineExtensionsTests
{
    /// <summary>An ordinary product line is described by the product's name alone.</summary>
    [Fact]
    public void ProductLine_IsTheProductName()
    {
        Line("Hosting", domain: null).Describe(null).Should().Be("Hosting");
    }

    /// <summary>A domain line names the domain, and a bundle order ends with the bundle's name.</summary>
    [Fact]
    public void DomainLineOfABundle_NamesTheDomainThenTheBundle()
    {
        Line("Domain Registration", "example.com").Describe("Starter").Should().Be("Domain Registration (example.com) (Starter)");
    }

    /// <summary>A renewal and a transfer say what they are; the product they are sold as is named after registration.</summary>
    /// <param name="action">What the line does with the domain.</param>
    /// <param name="expected">The text on the invoice.</param>
    [Theory]
    [InlineData(DomainAction.Renew, "Domain renewal: example.com")]
    [InlineData(DomainAction.Transfer, "Domain transfer: example.com")]
    public void RenewalAndTransfer_AreNotCalledARegistration(DomainAction action, string expected)
    {
        var line = Line("Domain Registration", "example.com");

        (line with { Item = line.Item with { DomainAction = action } }).Describe(null).Should().Be(expected);
    }

    /// <summary>
    /// A product name, a domain and a bundle name at their longest together fit the invoice column: the product and
    /// domain part is cut and the bundle's name stays whole at the end.
    /// </summary>
    [Fact]
    public void LongestProductDomainAndBundle_FitTheColumnAndKeepTheBundleName()
    {
        var bundleName = new string('b', ProductBundle.NameMaxLength);

        var description = Line(new string('p', 200), new string('d', 253)).Describe(bundleName);

        description.Length.Should().Be(InvoiceItem.DescriptionMaxLength);
        description.Should().EndWith($" ({bundleName})");
    }

    /// <summary>
    /// A line with options raises the product's line first, then one line per recurring option amount and per setup fee;
    /// an option that costs nothing raises no line, and only the product's line carries the snapshot.
    /// </summary>
    [Fact]
    public void LineWithOptions_ItemisesTheProductAndEachCharge()
    {
        var snapshot = new ProductSnapshot(1, BillingCycle.Monthly, false, null, null);
        var line = Line("VPS", domain: null) with
        {
            Snapshot = snapshot,
            Options =
            [
                new OrderOptionLine(Choose(ProductOptionType.Checkbox, "Backups", "Daily", null), new ProductOptionCharge(2m, 5m)),
                new OrderOptionLine(Choose(ProductOptionType.Text, "Hostname", "Hostname", "srv1"), new ProductOptionCharge(0m, 0m)),
            ],
        };

        var items = line.ToInvoiceItems(null).ToList();

        items.Select(i => i.Description).Should().Equal("VPS", "VPS - Backups: Daily", "VPS - Backups: Daily (setup fee)");
        items.Select(i => i.UnitPrice).Should().Equal(10m, 2m, 5m);
        items[0].ProductSnapshot.Should().Be(snapshot);
        items.Skip(1).Should().OnlyContain(i => i.ProductSnapshot == null);
        line.Total.Should().Be(17m);
    }

    /// <summary>Builds a choice of a one-option group.</summary>
    /// <param name="type">The group's type.</param>
    /// <param name="groupName">The group's name.</param>
    /// <param name="optionName">The option's name.</param>
    /// <param name="text">The typed value of a text group.</param>
    /// <returns>The choice.</returns>
    private static ChosenProductOption Choose(ProductOptionType type, string groupName, string optionName, string? text)
    {
        var group = ProductOptionGroup.Create(1, groupName, type, false, 0, null, null);
        var option = group.AddOption(optionName, 0m, ProductOptionPriceType.Fixed, 0m, 0);
        return group.Answer(new ProductOptionAnswer(group.Id, text is null ? option.Id : null, null, text))!;
    }

    /// <summary>Builds a priced line for a product, and for a registration of <paramref name="domain"/> when one is given.</summary>
    /// <param name="productName">The product's name.</param>
    /// <param name="domain">The domain name of a domain line, or <see langword="null"/> for a product line.</param>
    /// <returns>The priced line.</returns>
    private static PricedOrderLine Line(string productName, string? domain)
    {
        var item = new PlaceOrderItemDto(
            1, BillingCycle.Monthly, domain, null, domain is null ? null : DomainAction.Register);
        return new PricedOrderLine(item, productName, 10m, null);
    }
}
