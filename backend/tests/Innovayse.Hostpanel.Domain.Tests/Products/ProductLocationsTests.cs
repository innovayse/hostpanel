using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Domain.Tests.Products;

/// <summary>
/// Unit tests for the locations of a <see cref="Product"/>: what <see cref="Product.SetLocations"/> keeps and refuses, and how
/// <see cref="Product.ResolveLocation"/> turns a client's choice into the location a new server is created in.
/// </summary>
public class ProductLocationsTests
{
    /// <summary>The fixed moment every domain method in these tests is handed as "now".</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The ids are kept as written and in order, a blank one dropped and a repeat kept once.</summary>
    [Fact]
    public void SetLocations_KeepsTheIdsInOrder_DroppingBlanksAndRepeats()
    {
        var product = Vps();

        product.SetLocations(["eu-1", " ", "us-1", "eu-1"]);

        product.LocationIds.Should().Equal("eu-1", "us-1");
        product.ClientChoosesLocation.Should().BeTrue();
    }

    /// <summary>A product with one location or none does not let the client choose.</summary>
    [Fact]
    public void ClientChoosesLocation_OnlyWithSeveral()
    {
        var product = Vps();
        product.ClientChoosesLocation.Should().BeFalse();

        product.SetLocations(["eu-1"]);

        product.ClientChoosesLocation.Should().BeFalse();
    }

    /// <summary>A domain product has nothing provisioned on it, so it takes no location.</summary>
    [Fact]
    public void SetLocations_OnADomainProduct_IsRefused()
    {
        var product = Product.Create(1, "Domain", null, null, null, null, ProductType.Domain, 0m, 0m, Now);

        var act = () => product.SetLocations(["eu-1"]);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ProductsErrors.ProductDomainShapeInvalid);
    }

    /// <summary>An id longer than a product keeps, or more ids than it keeps, are refused.</summary>
    [Fact]
    public void SetLocations_BeyondTheLimits_IsRefused()
    {
        var product = Vps();

        var tooLong = () => product.SetLocations([new string('x', Product.LocationIdMaxLength + 1)]);
        var tooMany = () => product.SetLocations(Enumerable.Range(0, Product.MaxLocations + 1).Select(i => $"loc-{i}"));

        tooLong.Should().Throw<ArgumentOutOfRangeException>();
        tooMany.Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>The location a server is created in, by the allowed set and the client's choice.</summary>
    /// <param name="allowed">The allowed locations, comma separated; empty for none.</param>
    /// <param name="requested">The client's choice, or null for none.</param>
    /// <param name="expected">The resolved location, or null for the platform's default.</param>
    [Theory]
    [InlineData("", null, null)]
    [InlineData("", " ", null)]
    [InlineData("eu-1", null, "eu-1")]
    [InlineData("eu-1", "eu-1", "eu-1")]
    [InlineData("eu-1,us-1", "us-1", "us-1")]
    public void ResolveLocation_AnAllowedChoice_Resolves(string allowed, string? requested, string? expected)
    {
        Product.ResolveLocation(Split(allowed), requested).Should().Be(expected);
    }

    /// <summary>A choice the product does not allow, or a missing choice where one is needed, is refused.</summary>
    /// <param name="allowed">The allowed locations, comma separated; empty for none.</param>
    /// <param name="requested">The client's choice, or null for none.</param>
    [Theory]
    [InlineData("", "eu-1")]
    [InlineData("eu-1", "us-1")]
    [InlineData("eu-1,us-1", null)]
    [InlineData("eu-1,us-1", "ap-1")]
    [InlineData("eu-1,us-1", "EU-1")]
    public void ResolveLocation_ANotAllowedChoice_IsRefused(string allowed, string? requested)
    {
        var act = () => Product.ResolveLocation(Split(allowed), requested);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ProductsErrors.ProductLocationInvalid);
    }

    /// <summary>Creates a virtual server product with no location.</summary>
    /// <returns>The product.</returns>
    private static Product Vps() => Product.Create(1, "VPS", null, null, null, "Small", ProductType.Vps, 5m, 50m, Now);

    /// <summary>Splits a comma separated list.</summary>
    /// <param name="list">The list; empty for none.</param>
    /// <returns>The entries.</returns>
    private static string[] Split(string list) => list.Split(',', StringSplitOptions.RemoveEmptyEntries);
}
