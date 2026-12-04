using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services;

namespace Innovayse.Hostpanel.Domain.Tests.Services;

/// <summary>Unit tests for the configurable options a service is created with (<see cref="ServiceOption"/>).</summary>
public class ClientServiceOptionsTests
{
    /// <summary>A fixed moment for every service the tests create.</summary>
    private static readonly DateTimeOffset Now = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The options the order line sold are kept on the service.</summary>
    [Fact]
    public void CreateOrdered_KeepsTheOptions()
    {
        var svc = ClientService.CreateOrdered(
            1, 2, BillingCycle.Monthly, null, 17m, 12m, null, null, Now, orderItemId: 5,
            options: [new ServiceOptionTerms(2, 21, "Backups", "Daily", 1, null, 2m), new ServiceOptionTerms(4, null, "Hostname", null, 1, "srv1", 0m)]);

        Assert.Equal(2, svc.Options.Count);
        Assert.Equal("Daily", svc.Options[0].OptionName);
        Assert.Equal(2m, svc.Options[0].RecurringAmount);
        Assert.Equal("srv1", svc.Options[1].TextValue);
        Assert.Null(svc.Options[1].ProductOptionId);
    }

    /// <summary>A service ordered with no options has none.</summary>
    [Fact]
    public void CreateOrdered_WithoutOptions_HasNone() =>
        Assert.Empty(ClientService.CreateOrdered(1, 2, BillingCycle.Monthly, null, 10m, 8m, null, null, Now).Options);

    /// <summary>Options whose recurring amounts exceed the service's own are refused: they are part of it.</summary>
    [Fact]
    public void CreateOrdered_OptionsAboveTheRecurringAmount_AreRefused()
    {
        var ex = Assert.Throws<DomainRuleException>(() => ClientService.CreateOrdered(
            1, 2, BillingCycle.Monthly, null, 10m, 1m, null, null, Now,
            options: [new ServiceOptionTerms(2, 21, "Backups", "Daily", 1, null, 2m)]));

        Assert.Equal(ProductsErrors.ProductOptionAnswerInvalid, ex.Code);
    }

    /// <summary>A group answered twice is refused.</summary>
    [Fact]
    public void CreateOrdered_GroupTwice_IsRefused() =>
        Assert.Throws<DomainRuleException>(() => ClientService.CreateOrdered(
            1, 2, BillingCycle.Monthly, null, 10m, 10m, null, null, Now,
            options: [new ServiceOptionTerms(2, 21, "Backups", "Daily", 1, null, 1m), new ServiceOptionTerms(2, 22, "Backups", "Weekly", 1, null, 1m)]));

    /// <summary>A unit count below one is refused.</summary>
    [Fact]
    public void CreateOrdered_ZeroQuantity_IsRefused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ClientService.CreateOrdered(
            1, 2, BillingCycle.Monthly, null, 10m, 10m, null, null, Now,
            options: [new ServiceOptionTerms(3, 31, "Extra IPs", "IPv4", 0, null, 0m)]));
}
