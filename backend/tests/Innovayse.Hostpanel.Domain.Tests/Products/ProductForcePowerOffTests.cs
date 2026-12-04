using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Products;

/// <summary>Unit tests for <see cref="Product.AllowClientForcePowerOff"/>: off for a new product, and switched by <see cref="Product.SetAllowClientForcePowerOff"/>.</summary>
public class ProductForcePowerOffTests
{
    /// <summary>The fixed moment every domain method in these tests is handed as "now".</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A new product does not let its clients cut the power of a server: the operator opts in.</summary>
    [Fact]
    public void NewProduct_DoesNotAllowClientsToForcePowerOff()
    {
        Vps().AllowClientForcePowerOff.Should().BeFalse();
    }

    /// <summary>The setting is switched on and off again.</summary>
    [Fact]
    public void SetAllowClientForcePowerOff_SwitchesTheSetting()
    {
        var product = Vps();

        product.SetAllowClientForcePowerOff(true);
        product.AllowClientForcePowerOff.Should().BeTrue();

        product.SetAllowClientForcePowerOff(false);
        product.AllowClientForcePowerOff.Should().BeFalse();
    }

    /// <summary>Builds a virtual server product.</summary>
    /// <returns>The product.</returns>
    private static Product Vps() => Product.Create(1, "VPS", null, null, null, "Small", ProductType.Vps, 5m, 50m, Now);
}
