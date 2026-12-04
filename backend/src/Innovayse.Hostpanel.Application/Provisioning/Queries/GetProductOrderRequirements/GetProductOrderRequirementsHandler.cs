using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.GetProductOrderRequirements;

/// <summary>Tells the order screens what an order for a product must carry; see <see cref="ProductSshKeyPolicy.IsRequiredAsync"/>.</summary>
public sealed class GetProductOrderRequirementsHandler
{
    /// <summary>Knows whether the product's platform needs an SSH key.</summary>
    private readonly ProductSshKeyPolicy _policy;

    /// <summary>Initializes a new instance of <see cref="GetProductOrderRequirementsHandler"/>.</summary>
    /// <param name="policy">Knows whether the product's platform needs an SSH key.</param>
    public GetProductOrderRequirementsHandler(ProductSshKeyPolicy policy)
    {
        _policy = policy;
    }

    /// <summary>Handles <see cref="GetProductOrderRequirementsQuery"/>.</summary>
    /// <param name="query">The product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The requirements, or <c>PRODUCT_NOT_FOUND</c>.</returns>
    public async Task<Result<ProductOrderRequirementsDto>> HandleAsync(GetProductOrderRequirementsQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var required = await _policy.IsRequiredAsync(query.ProductId, ct);
        return required.IsFailure
            ? Result<ProductOrderRequirementsDto>.FailureCode(required.ErrorCode!)
            : Result<ProductOrderRequirementsDto>.Success(new ProductOrderRequirementsDto(required.Value));
    }
}
