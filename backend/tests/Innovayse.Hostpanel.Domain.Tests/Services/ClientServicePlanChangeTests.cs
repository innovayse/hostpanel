using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services;

namespace Innovayse.Hostpanel.Domain.Tests.Services;

/// <summary>Plan changes on <see cref="ClientService"/>.</summary>
public sealed class ClientServicePlanChangeTests
{
    /// <summary>The moment the service in these tests starts billing from and every method is handed as "now".</summary>
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Builds an active monthly service on product 1.</summary>
    /// <returns>The activated service.</returns>
    private static ClientService Active()
    {
        var service = ClientService.Create(1, 1, BillingCycle.Monthly, Now);
        service.Activate("ref", Now, Now);
        return service;
    }

    /// <summary>The plan and the recurring price change; the cycle and the renewal date stay.</summary>
    [Fact]
    public void ChangePlan_MovesTheProductAndThePrice_AndKeepsTheCycle()
    {
        var service = Active();
        var renewal = service.NextRenewalAt;

        service.ChangePlan(2, 19.99m, []);

        service.ProductId.Should().Be(2);
        service.RecurringAmount.Should().Be(19.99m);
        service.BillingCycle.Should().Be(BillingCycle.Monthly);
        service.NextRenewalAt.Should().Be(renewal);
    }

    /// <summary>A service that is not active (pending, suspended, terminated) keeps its plan.</summary>
    [Fact]
    public void ChangePlan_OnAPendingService_Throws()
    {
        var service = ClientService.Create(1, 1, BillingCycle.Monthly, Now);

        var act = () => service.ChangePlan(2, 5m, []);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ServicesErrors.ServicePlanChangeNotActive);
        service.ProductId.Should().Be(1);
    }

    /// <summary>A negative price is refused.</summary>
    [Fact]
    public void ChangePlan_WithANegativePrice_Throws()
    {
        var service = Active();

        var act = () => service.ChangePlan(2, -1m, []);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>The carried options replace the old ones, and the amount includes them.</summary>
    [Fact]
    public void ChangePlan_ReplacesTheOptionsWithTheCarriedOnes()
    {
        var service = ClientService.CreateOrdered(
            1, 1, BillingCycle.Monthly, null, 15m, 15m, null, null, Now,
            options: [new ServiceOptionTerms(1, 10, "Disk", "50 GB", 1, null, 3m), new ServiceOptionTerms(2, 20, "Backups", "Daily", 1, null, 2m)]);
        service.Activate("ref", Now, Now);

        service.ChangePlan(2, 25m, [new ServiceOptionTerms(100, 1000, "Disk", "50 GB", 1, null, 5m)]);

        service.RecurringAmount.Should().Be(25m);
        var option = service.Options.Should().ContainSingle().Subject;
        option.ProductOptionGroupId.Should().Be(100);
        option.RecurringAmount.Should().Be(5m);
    }

    /// <summary>Carried options that add up to more than the new amount are refused and nothing changes.</summary>
    [Fact]
    public void ChangePlan_WithOptionsAboveTheAmount_Throws()
    {
        var service = Active();

        var act = () => service.ChangePlan(2, 4m, [new ServiceOptionTerms(100, 1000, "Disk", "50 GB", 1, null, 5m)]);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ProductsErrors.ProductOptionAnswerInvalid);
        service.ProductId.Should().Be(1);
        service.Options.Should().BeEmpty();
    }
}
