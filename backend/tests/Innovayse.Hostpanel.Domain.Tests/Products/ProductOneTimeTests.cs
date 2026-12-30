using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services;
using Innovayse.Hostpanel.Domain.Services.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Products;

/// <summary>A product sold once through the plugin sales API, and the service an order of it raises.</summary>
public sealed class ProductOneTimeTests
{
    /// <summary>A fixed moment.</summary>
    private static readonly DateTimeOffset Now = new(2031, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>A digital product becomes a plugin's one-off offer and can be removed and offered again.</summary>
    [Fact]
    public void DigitalProduct_BecomesAnOfferThatIsRetiredAndRestored()
    {
        var product = NewProduct(ProductType.Digital);

        product.OfferAsPluginSale("seller", "pack-1");
        product.RemoveOffer();

        product.IsOneTime.Should().BeTrue();
        product.OwnerPluginId.Should().Be("seller");
        product.OfferKey.Should().Be("pack-1");
        product.IsOfferRemoved.Should().BeTrue();
        product.IsPluginOffer.Should().BeTrue("a retired offer's delivered services are still no hosting");
        product.Status.Should().Be(ProductStatus.Inactive);

        product.RestoreOffer();
        product.IsOfferRemoved.Should().BeFalse();
    }

    /// <summary>Only a digital product can be sold once.</summary>
    [Fact]
    public void HostingProduct_CannotBeSoldOnce()
    {
        var product = NewProduct(ProductType.SharedHosting);

        var act = () => product.OfferAsPluginSale("seller", "pack");

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ProductsErrors.ProductOneTimeInvalid);
        product.IsOneTime.Should().BeFalse();
    }

    /// <summary>A product bought once offers no trial.</summary>
    [Fact]
    public void OneTimeProduct_RefusesATrial()
    {
        var product = NewProduct(ProductType.Digital);
        product.OfferAsPluginSale("seller", "pack");

        var act = () => product.ConfigureTrial(new ProductTrial(true, 7, false, [], 3));

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ProductsErrors.ProductOneTimeInvalid);
    }

    /// <summary>A service bought once is paid with its first invoice and is never due again, activation included.</summary>
    [Fact]
    public void OneTimeService_NeverRenews()
    {
        var service = ClientService.CreateOrdered(
            1, 2, BillingCycle.Monthly, null, 9m, 9m, null, null, Now, isOneTime: true);

        service.ActivateDigital(Now);

        service.IsOneTime.Should().BeTrue();
        service.Status.Should().Be(ServiceStatus.Active);
        service.FirstPaymentAmount.Should().Be(9m);
        service.RecurringAmount.Should().Be(0m);
        service.AutoRenew.Should().BeFalse();
        service.NextRenewalAt.Should().BeNull();
    }

    /// <summary>Nothing staff can change afterwards makes a service bought once renew.</summary>
    [Fact]
    public void OneTimeService_RefusesEveryWayOfRenewing()
    {
        var service = ClientService.CreateOrdered(
            1, 2, BillingCycle.Monthly, null, 9m, 9m, null, null, Now, isOneTime: true);
        ServiceBillingTerms Terms(decimal recurring, DateTimeOffset? next) =>
            new(BillingCycle.Monthly, 1, 9m, recurring, next, null, null, null);

        Action[] acts =
        [
            () => service.ChangeBillingTerms(Terms(9m, null)),
            () => service.ChangeBillingTerms(Terms(0m, Now.AddMonths(1))),
            () => service.SetAutoRenew(true),
            () => service.ConfigureAutomation(true, false, null, false, null),
        ];

        foreach (var act in acts)
        {
            act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ServicesErrors.ServiceOneTimeNeverRenews);
        }

        service.ChangeBillingTerms(Terms(0m, null));
        service.ConfigureAutomation(false, false, null, false, null);
        service.RecurringAmount.Should().Be(0m);
        service.NextRenewalAt.Should().BeNull();
        service.AutoRenew.Should().BeFalse();
    }

    /// <summary>Builds a product of a type.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The product.</returns>
    private static Product NewProduct(ProductType type) =>
        Product.Create(1, "Pack", null, null, null, null, type, 0m, 0m, Now);
}
