using Innovayse.Hostpanel.Domain.Products;

namespace Innovayse.Hostpanel.Domain.Tests.Products;

/// <summary>Unit tests for <see cref="ProductPanelOptions"/>, the choices a product hands the provisioning panel's plugin.</summary>
public sealed class ProductPanelOptionsTests
{
    /// <summary>No options is the empty set, and blank values are left out.</summary>
    [Fact]
    public void From_LeavesOutBlankValues()
    {
        ProductPanelOptions.From(null).IsEmpty.Should().BeTrue();
        ProductPanelOptions.From(new Dictionary<string, string> { ["template"] = " " }).Serialize().Should().BeNull();
    }

    /// <summary>Values are trimmed, keys kept exactly, and the stored form reads back to the same set.</summary>
    [Fact]
    public void From_RoundTripsThroughTheStoredForm()
    {
        var options = ProductPanelOptions.From(new Dictionary<string, string> { ["template"] = " 5 ", ["limits.memory"] = "2048" });

        options.Values.Should().BeEquivalentTo(new Dictionary<string, string> { ["template"] = "5", ["limits.memory"] = "2048" });
        ProductPanelOptions.Parse(options.Serialize()).Should().Be(options);
    }

    /// <summary>A key or a value outside the rules is refused with the product code.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData("-template", "5")]
    [InlineData("tem plate", "5")]
    [InlineData("template", "line\nbreak")]
    public void From_BadKeyOrValue_IsRefused(string key, string value)
    {
        var act = () => ProductPanelOptions.From(new Dictionary<string, string> { [key] = value });

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ProductsErrors.ProductPanelOptionsInvalid);
    }

    /// <summary>More options than a product keeps are refused.</summary>
    [Fact]
    public void From_TooMany_IsRefused()
    {
        var many = Enumerable.Range(0, ProductPanelOptions.MaxCount + 1).ToDictionary(i => $"k{i}", _ => "v");

        var act = () => ProductPanelOptions.From(many);

        act.Should().Throw<DomainRuleException>().Which.Code.Should().Be(ProductsErrors.ProductPanelOptionsInvalid);
    }
}
