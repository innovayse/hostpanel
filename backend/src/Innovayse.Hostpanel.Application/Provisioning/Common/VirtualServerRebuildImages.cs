using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// Narrows the images a platform lists to the ones the product of a service lets a client rebuild from. The one place that rule is
/// written, so the list a client is offered and the check before an image is installed can never disagree. Products belong to the
/// Products module, so the product is read through its query.
/// </summary>
public sealed class VirtualServerRebuildImages
{
    /// <summary>Reads the product from the Products module.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Initializes a new instance of the <see cref="VirtualServerRebuildImages"/> class.</summary>
    /// <param name="bus">Reads the product from the Products module.</param>
    public VirtualServerRebuildImages(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>Keeps the platform's images that the product allows a rebuild from.</summary>
    /// <param name="productId">The product the service was ordered from.</param>
    /// <param name="platformImages">What the platform lists, which stays the only authority on which image ids exist.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Every platform image when the product lists none (the product is unrestricted, as every product made before images were chosen),
    /// otherwise the platform images the product lists, in the platform's order; none when the product cannot be read, so a failure to
    /// read the rule never widens it.
    /// </returns>
    public async Task<IReadOnlyList<VirtualServerImageDto>> AllowedAsync(
        int productId, IReadOnlyList<VirtualServerImageDto> platformImages, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(platformImages);

        var products = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(new GetProductsByIdsQuery([productId]), ct);
        if (products.Value?.FirstOrDefault() is not { } product)
        {
            return [];
        }

        return product.RebuildImageIds.Count == 0
            ? platformImages
            : platformImages.Where(image => product.RebuildImageIds.Contains(image.Id, StringComparer.Ordinal)).ToList();
    }
}
