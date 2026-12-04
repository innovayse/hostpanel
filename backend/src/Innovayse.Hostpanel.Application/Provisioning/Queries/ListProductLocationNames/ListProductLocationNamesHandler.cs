using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListProductLocationNames;

/// <summary>Names a product's allowed locations; see <see cref="ProductLocationCatalog.NameAllowedAsync"/>.</summary>
public sealed class ListProductLocationNamesHandler
{
    /// <summary>Knows the product's locations and how the platform names them.</summary>
    private readonly ProductLocationCatalog _catalog;

    /// <summary>Initializes a new instance of <see cref="ListProductLocationNamesHandler"/>.</summary>
    /// <param name="catalog">Knows the product's locations and how the platform names them.</param>
    public ListProductLocationNamesHandler(ProductLocationCatalog catalog)
    {
        _catalog = catalog;
    }

    /// <summary>Handles <see cref="ListProductLocationNamesQuery"/>.</summary>
    /// <param name="query">The product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The allowed locations, named, or a failure code as the catalog documents.</returns>
    public Task<Result<IReadOnlyList<VirtualServerLocationDto>>> HandleAsync(ListProductLocationNamesQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        return _catalog.NameAllowedAsync(query.ProductId, ct);
    }
}
