using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Products;

/// <summary>Unit tests for the vendor licence product a <see cref="ProductType.Licence"/> <see cref="Product"/> sells.</summary>
public class ProductLicenceTests
{
    /// <summary>The fixed moment every domain method in these tests is handed as "now".</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A new product names no licence product.</summary>
    [Fact]
    public void LicenceProductId_IsNullUntilSet()
    {
        Licence().LicenceProductId.Should().BeNull();
    }

    /// <summary>The id is kept as the plugin wrote it, only trimmed.</summary>
    [Fact]
    public void SetLicenceProduct_KeepsTheTrimmedId()
    {
        var product = Licence();

        product.SetLicenceProduct("  cpanel-solo ");

        product.LicenceProductId.Should().Be("cpanel-solo");
    }

    /// <summary>A blank id clears the choice.</summary>
    [Fact]
    public void SetLicenceProduct_Blank_Clears()
    {
        var product = Licence();
        product.SetLicenceProduct("cpanel-solo");

        product.SetLicenceProduct("  ");

        product.LicenceProductId.Should().BeNull();
    }

    /// <summary>An id longer than the column keeps is refused.</summary>
    [Fact]
    public void SetLicenceProduct_TooLong_IsRefused()
    {
        var act = () => Licence().SetLicenceProduct(new string('x', Product.LicenceProductIdMaxLength + 1));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>Creates a licence product with no vendor product chosen.</summary>
    /// <returns>The product.</returns>
    private static Product Licence() => Product.Create(1, "cPanel licence", null, null, null, null, ProductType.Licence, 5m, 50m, Now);
}
