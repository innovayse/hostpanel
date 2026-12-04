using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListMyServiceLocations;

/// <summary>
/// Handles <see cref="ListMyServiceLocationsQuery"/>: checks the caller owns the service, then names its product's allowed
/// locations through <see cref="ProductLocationCatalog.NameAllowedAsync"/>, the same read the staff screens use.
/// </summary>
public sealed class ListMyServiceLocationsHandler
{
    /// <summary>Checks that a service belongs to the calling client and reads its product.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Knows the product's locations and how the platform names them.</summary>
    private readonly ProductLocationCatalog _catalog;

    /// <summary>Initializes a new instance of <see cref="ListMyServiceLocationsHandler"/>.</summary>
    /// <param name="ownership">Checks that a service belongs to the calling client and reads its product.</param>
    /// <param name="catalog">Knows the product's locations and how the platform names them.</param>
    public ListMyServiceLocationsHandler(IServiceOwnership ownership, ProductLocationCatalog catalog)
    {
        _ownership = ownership;
        _catalog = catalog;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The product's allowed locations, named; <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; or a failure code as
    /// the catalog documents.
    /// </returns>
    public async Task<Result<IReadOnlyList<VirtualServerLocationDto>>> HandleAsync(ListMyServiceLocationsQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var productId = await _ownership.GetOwnedProductIdAsync(query.ServiceId, ct);
        if (productId.IsFailure)
        {
            return Result<IReadOnlyList<VirtualServerLocationDto>>.FailureCode(productId.ErrorCode!);
        }

        return await _catalog.NameAllowedAsync(productId.Value, ct);
    }
}
