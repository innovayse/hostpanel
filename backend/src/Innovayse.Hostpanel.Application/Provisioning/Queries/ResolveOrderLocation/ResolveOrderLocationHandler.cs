using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ResolveOrderLocation;

/// <summary>Resolves an order line's location; see <see cref="ProductLocationCatalog.ResolveAsync"/>.</summary>
public sealed class ResolveOrderLocationHandler
{
    /// <summary>Knows which of the product's locations the platform offers.</summary>
    private readonly ProductLocationCatalog _catalog;

    /// <summary>Initializes a new instance of <see cref="ResolveOrderLocationHandler"/>.</summary>
    /// <param name="catalog">Knows which of the product's locations the platform offers.</param>
    public ResolveOrderLocationHandler(ProductLocationCatalog catalog)
    {
        _catalog = catalog;
    }

    /// <summary>Handles <see cref="ResolveOrderLocationQuery"/>.</summary>
    /// <param name="query">The product, the choice and who it is resolved for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The location id or <see langword="null"/> for the platform's default, or a failure code as the catalog documents.</returns>
    public Task<Result<string?>> HandleAsync(ResolveOrderLocationQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        return _catalog.ResolveAsync(query.ProductId, query.LocationId, query.Mode, ct);
    }
}
