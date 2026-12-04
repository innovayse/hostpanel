using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services;

namespace Innovayse.Hostpanel.Domain.Tests.Services;

/// <summary>Which options <see cref="ServiceOptionCarryOver"/> carries to a new plan, and at what price.</summary>
public sealed class ServiceOptionCarryOverTests
{
    /// <summary>The moment the services in these tests are ordered.</summary>
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The base currency, which is also the client's here.</summary>
    private static readonly Currency Usd = Currency.Create("USD", "840", "$", "", 2, 1m, isBase: true);

    /// <summary>A list option with the same group and option name is carried, re-priced at the new plan's price.</summary>
    [Fact]
    public void Plan_CarriesAMatchingListOption_AtTheNewPlansPrice()
    {
        var service = Ordered(new ServiceOptionTerms(1, 10, "Disk", "50 GB", 1, null, 3m));
        var disk = Group(100, "disk", ProductOptionType.Dropdown);
        SetId(disk.AddOption("50 gb", 5m, ProductOptionPriceType.Fixed, 0m, 0), 1000);

        var result = ServiceOptionCarryOver.Plan(service.Options, [disk], 20m, BillingCycle.Monthly, Usd, Usd);

        result.Dropped.Should().BeEmpty();
        var carried = result.Carried.Should().ContainSingle().Subject;
        carried.ProductOptionGroupId.Should().Be(100);
        carried.ProductOptionId.Should().Be(1000);
        carried.RecurringAmount.Should().Be(5m);
        result.CarriedAmount.Should().Be(5m);
    }

    /// <summary>An option whose group or option the new plan lacks is dropped.</summary>
    [Fact]
    public void Plan_DropsOptionsTheNewPlanDoesNotOffer()
    {
        var service = Ordered(
            new ServiceOptionTerms(1, 10, "Disk", "50 GB", 1, null, 3m),
            new ServiceOptionTerms(2, 20, "Backups", "Daily", 1, null, 2m));
        var disk = Group(100, "Disk", ProductOptionType.Dropdown);
        SetId(disk.AddOption("100 GB", 5m, ProductOptionPriceType.Fixed, 0m, 0), 1000);

        var result = ServiceOptionCarryOver.Plan(service.Options, [disk], 20m, BillingCycle.Monthly, Usd, Usd);

        result.Carried.Should().BeEmpty();
        result.Dropped.Select(o => o.GroupName).Should().BeEquivalentTo("Disk", "Backups");
    }

    /// <summary>A quantity is carried when the new range allows it, priced per unit; outside the range it is dropped.</summary>
    /// <param name="max">The maximum quantity of the new option range.</param>
    /// <param name="carried">Whether the quantity is expected to be carried over.</param>
    [Theory]
    [InlineData(10, true)]
    [InlineData(2, false)]
    public void Plan_CarriesAQuantityOnlyInsideTheNewRange(int max, bool carried)
    {
        var service = Ordered(new ServiceOptionTerms(1, null, "Extra IPs", null, 3, null, 6m));
        var ips = ProductOptionGroup.Create(2, "Extra IPs", ProductOptionType.Quantity, false, 0, 0, max);
        SetId(ips, 100);
        SetId(ips.AddOption("IP", 1.5m, ProductOptionPriceType.Fixed, 0m, 0), 1000);

        var result = ServiceOptionCarryOver.Plan(service.Options, [ips], 20m, BillingCycle.Monthly, Usd, Usd);

        result.Carried.Should().HaveCount(carried ? 1 : 0);
        result.Dropped.Should().HaveCount(carried ? 0 : 1);
        if (carried)
        {
            result.Carried[0].Quantity.Should().Be(3);
            result.Carried[0].RecurringAmount.Should().Be(4.5m);
        }
    }

    /// <summary>A percentage option is a share of the new plan's price.</summary>
    [Fact]
    public void Plan_PricesAPercentageOptionOnTheNewPlanPrice()
    {
        var service = Ordered(new ServiceOptionTerms(1, 10, "Support", "Priority", 1, null, 1m));
        var support = Group(100, "Support", ProductOptionType.Radio);
        SetId(support.AddOption("Priority", 10m, ProductOptionPriceType.Percentage, 0m, 0), 1000);

        var result = ServiceOptionCarryOver.Plan(service.Options, [support], 40m, BillingCycle.Monthly, Usd, Usd);

        result.Carried.Should().ContainSingle().Which.RecurringAmount.Should().Be(4m);
    }

    /// <summary>A text value is carried to a text group of the same name.</summary>
    [Fact]
    public void Plan_CarriesATextValue()
    {
        var service = Ordered(new ServiceOptionTerms(1, null, "Hostname", null, 1, "web1", 0m));
        var hostname = Group(100, "Hostname", ProductOptionType.Text);
        SetId(hostname.AddOption("Hostname", 0m, ProductOptionPriceType.Fixed, 0m, 0), 1000);

        var result = ServiceOptionCarryOver.Plan(service.Options, [hostname], 20m, BillingCycle.Monthly, Usd, Usd);

        result.Carried.Should().ContainSingle().Which.TextValue.Should().Be("web1");
    }

    /// <summary>A group with no options is not offered, so nothing is carried into it.</summary>
    [Fact]
    public void Plan_IgnoresAGroupWithNoOptions()
    {
        var service = Ordered(new ServiceOptionTerms(1, 10, "Disk", "50 GB", 1, null, 3m));
        var empty = Group(100, "Disk", ProductOptionType.Dropdown);

        var result = ServiceOptionCarryOver.Plan(service.Options, [empty], 20m, BillingCycle.Monthly, Usd, Usd);

        result.Carried.Should().BeEmpty();
        result.Dropped.Should().ContainSingle();
    }

    /// <summary>Builds an active service ordered with the given options.</summary>
    /// <param name="options">The options.</param>
    /// <returns>The service.</returns>
    private static ClientService Ordered(params ServiceOptionTerms[] options) =>
        ClientService.CreateOrdered(1, 1, BillingCycle.Monthly, null, 30m, 30m, null, null, Now, options: options);

    /// <summary>Builds an option group of product 2 with an id.</summary>
    /// <param name="id">The group's id.</param>
    /// <param name="name">The group's name.</param>
    /// <param name="type">The group's type.</param>
    /// <returns>The group.</returns>
    private static ProductOptionGroup Group(int id, string name, ProductOptionType type)
    {
        var group = ProductOptionGroup.Create(2, name, type, false, 0, null, null);
        SetId(group, id);
        return group;
    }

    /// <summary>Gives an entity the id the database would.</summary>
    /// <param name="entity">The entity.</param>
    /// <param name="id">The id.</param>
    private static void SetId(object entity, int id) =>
        entity.GetType().GetProperty("Id")!.SetValue(entity, id);
}
