using Innovayse.Hostpanel.Application.Plugins.Common;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Reads the facts the plugin host API shares about one client from tables other modules own (clients, services,
/// invoices). A port, so the host API holds no data context: each method reads only the columns its record carries and
/// cuts its list in the query, so a client with thousands of rows never loads more than a plugin may see.
/// </summary>
public interface IPluginHostFactsReader
{
    /// <summary>Reads the name parts and owner subject of a client.</summary>
    /// <param name="clientId">Client primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The client's profile parts, or <see langword="null"/> when no such client exists.</returns>
    public Task<PluginHostClientDto?> FindClientAsync(int clientId, CancellationToken ct);

    /// <summary>
    /// Lists a client's newest services: at most <see cref="PluginHostLimits.MaxListed"/>, newest first (creation moment,
    /// then id, descending).
    /// </summary>
    /// <param name="clientId">Client primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The services; empty when the client has none or does not exist.</returns>
    public Task<IReadOnlyList<PluginHostServiceDto>> ListNewestServicesAsync(int clientId, CancellationToken ct);

    /// <summary>
    /// Lists a client's newest invoices the client may see (no drafts): at most <see cref="PluginHostLimits.MaxListed"/>,
    /// newest first (creation moment, then id, descending).
    /// </summary>
    /// <param name="clientId">Client primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The invoices; empty when the client has none or does not exist.</returns>
    public Task<IReadOnlyList<PluginHostInvoiceDto>> ListNewestInvoicesAsync(int clientId, CancellationToken ct);

    /// <summary>
    /// Lists the domains of a client's active services on the given products: at most
    /// <see cref="PluginHostLimits.MaxListed"/>, newest first. A service with no domain is left out. The value is what was
    /// typed at the order, not a checked host name.
    /// </summary>
    /// <param name="clientId">Client primary key.</param>
    /// <param name="productIds">The products whose services count; none lists nothing.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The domains as stored; empty when the client has none or does not exist.</returns>
    public Task<IReadOnlyList<string>> ListActiveServiceDomainsAsync(
        int clientId, IReadOnlyCollection<int> productIds, CancellationToken ct);

    /// <summary>Reads the id and name of every given product that exists, hidden or retired ones included, ordered by id.</summary>
    /// <param name="productIds">The products, already cut to the SDK's cap by the caller.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The products found; empty when none exists.</returns>
    public Task<IReadOnlyList<PluginHostProductDto>> ListProductsAsync(
        IReadOnlyCollection<int> productIds, CancellationToken ct);

    /// <summary>
    /// Reads the id and name of the given products a client-area caller could see in the portal, ordered by id: a product
    /// the catalogue offers (active, in an active group), or the product of one of <paramref name="ownerClientId"/>'s
    /// services. Any other product is left out.
    /// </summary>
    /// <param name="productIds">The products, already cut to the SDK's cap by the caller.</param>
    /// <param name="ownerClientId">
    /// The client whose services make their products visible, or <see langword="null"/> when only the offered catalogue counts.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The visible products found; empty when none is.</returns>
    public Task<IReadOnlyList<PluginHostProductDto>> ListClientVisibleProductsAsync(
        IReadOnlyCollection<int> productIds, int? ownerClientId, CancellationToken ct);
}
