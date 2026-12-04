using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListProductLocations;

/// <summary>Lists the locations a client may choose when ordering a product; see <see cref="ProductLocationCatalog.ListChoicesAsync"/>.</summary>
public sealed class ListProductLocationsHandler
{
    /// <summary>Knows which of the product's locations the platform offers.</summary>
    private readonly ProductLocationCatalog _catalog;

    /// <summary>Initializes a new instance of <see cref="ListProductLocationsHandler"/>.</summary>
    /// <param name="catalog">Knows which of the product's locations the platform offers.</param>
    public ListProductLocationsHandler(ProductLocationCatalog catalog)
    {
        _catalog = catalog;
    }

    /// <summary>Handles <see cref="ListProductLocationsQuery"/>.</summary>
    /// <param name="query">The product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The choices, empty when the product does not let the client choose, or a failure code as the catalog documents.</returns>
    public Task<Result<IReadOnlyList<VirtualServerLocationDto>>> HandleAsync(ListProductLocationsQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        return _catalog.ListChoicesAsync(query.ProductId, ct);
    }
}
