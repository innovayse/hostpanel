using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Application.Plugins.Common;

namespace Innovayse.Hostpanel.Infrastructure.Plugins.Extensions;

/// <summary>Maps the host's <see cref="PluginHostProductDto"/> to the SDK's <see cref="PluginProduct"/>.</summary>
public static class PluginHostProductDtoExtensions
{
    /// <summary>Maps one product row to the record a plugin sees.</summary>
    /// <param name="product">The product columns the host shares with a plugin.</param>
    /// <returns>The SDK's product record carrying the same values.</returns>
    public static PluginProduct ToPlugin(this PluginHostProductDto product)
    {
        return new PluginProduct(product.Id, product.Name);
    }
}
