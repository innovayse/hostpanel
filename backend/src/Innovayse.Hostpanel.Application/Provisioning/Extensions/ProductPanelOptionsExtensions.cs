using Innovayse.Hostpanel.Application.Products.Common;

namespace Innovayse.Hostpanel.Application.Provisioning.Extensions;

/// <summary>
/// The one place the options an operator stored on a product are turned into what a panel's plugin receives, so the create and the
/// package change hand the plugin the same choices.
/// </summary>
public static class ProductPanelOptionsExtensions
{
    /// <summary>Gets the product's panel options in the form an order carries.</summary>
    /// <param name="product">The product the account is provisioned for or moved to.</param>
    /// <returns>The options by key, or <see langword="null"/> when the product has none.</returns>
    public static IReadOnlyDictionary<string, string>? ToOrderOptions(this ProductDto product)
    {
        ArgumentNullException.ThrowIfNull(product);

        return product.PanelOptions is { Count: > 0 } options ? options : null;
    }
}
