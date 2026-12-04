using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// The locations a client may place a virtual server of a product in: the product's allowed set (<see cref="Product.LocationIds"/>)
/// as the platform behind the product's server group still lists it, offering the product's plan. The one place the order screen
/// and the order itself learn that, so a client is never offered a location the order would then refuse. It also names the
/// allowed locations for the screens that show where a service stands, and resolves the location of a server staff import.
/// </summary>
public sealed class ProductLocationCatalog
{
    /// <summary>Reads the product from the Products module.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Picks a platform server of the product's server group.</summary>
    private readonly IServerSelector _servers;

    /// <summary>Creates the gateway configured for the platform server.</summary>
    private readonly IVirtualServerGatewayFactory _gateways;

    /// <summary>Logs a platform failure without putting its detail on the wire.</summary>
    private readonly ILogger<ProductLocationCatalog> _logger;

    /// <summary>Initializes a new instance of the <see cref="ProductLocationCatalog"/> class.</summary>
    /// <param name="bus">Reads the product from the Products module.</param>
    /// <param name="servers">Picks a platform server of the product's server group.</param>
    /// <param name="gateways">Creates the gateway configured for the platform server.</param>
    /// <param name="logger">Logs a platform failure without putting its detail on the wire.</param>
    public ProductLocationCatalog(
        IMessageBus bus, IServerSelector servers, IVirtualServerGatewayFactory gateways, ILogger<ProductLocationCatalog> logger)
    {
        _bus = bus;
        _servers = servers;
        _gateways = gateways;
        _logger = logger;
    }

    /// <summary>Lists the locations a client may choose for an active product, in the order the product lists them.</summary>
    /// <param name="productId">The product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The choices; empty when the product does not let the client choose (it allows none or one). Or <c>PRODUCT_NOT_FOUND</c>,
    /// <c>PRODUCT_NOT_AVAILABLE</c> for a product that is not on sale, <c>NO_ELIGIBLE_SERVER</c> when its server group has no
    /// virtual server platform, the platform's refusal code, or <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>.
    /// </returns>
    public async Task<Result<IReadOnlyList<VirtualServerLocationDto>>> ListChoicesAsync(int productId, CancellationToken ct)
    {
        var product = await FindOnSaleAsync(productId, ct);
        if (product.IsFailure)
        {
            return Result<IReadOnlyList<VirtualServerLocationDto>>.FailureCode(product.ErrorCode!);
        }

        return Product.LetsClientChooseLocation(product.Value!.LocationIds)
            ? await ListOfferedAsync(product.Value!, ct)
            : Result<IReadOnlyList<VirtualServerLocationDto>>.Success([]);
    }

    /// <summary>
    /// Names every location a product allows, whatever its status and however many it allows, for showing the location a service or
    /// order line carries. A location the platform no longer lists is named by its id.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The allowed locations in the product's order, empty when it allows none (the platform is then not asked). Or
    /// <c>PRODUCT_NOT_FOUND</c>, and the platform codes of <see cref="ListChoicesAsync"/>.
    /// </returns>
    public async Task<Result<IReadOnlyList<VirtualServerLocationDto>>> NameAllowedAsync(int productId, CancellationToken ct)
    {
        var product = await FindAsync(productId, ct);
        if (product is null)
        {
            return Result<IReadOnlyList<VirtualServerLocationDto>>.FailureCode(HostpanelErrorCodes.PRODUCT_NOT_FOUND);
        }

        if (product.LocationIds.Count == 0)
        {
            return Result<IReadOnlyList<VirtualServerLocationDto>>.Success([]);
        }

        var listed = await ListPlatformAsync(product, ct);
        if (listed.IsFailure)
        {
            return listed;
        }

        IReadOnlyList<VirtualServerLocationDto> named = product.LocationIds
            .Select(id => listed.Value!.FirstOrDefault(l => string.Equals(l.Id, id, StringComparison.Ordinal))
                ?? new VirtualServerLocationDto(id, id, null, null, null))
            .ToList();
        return Result<IReadOnlyList<VirtualServerLocationDto>>.Success(named);
    }

    /// <summary>
    /// Resolves the location a virtual server of a product is placed in: the product's fixed location, the chosen one when the
    /// product allows it, or none. For <see cref="LocationResolutionMode.ClientOrder"/> the product must be on sale and a choice
    /// must still be offered by the platform; for <see cref="LocationResolutionMode.StaffImport"/> the server already exists, so
    /// any product status is accepted and the platform is not asked.
    /// </summary>
    /// <param name="productId">The product.</param>
    /// <param name="requested">The location chosen, or <see langword="null"/> for none.</param>
    /// <param name="mode">Who the location is resolved for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The location id, or <see langword="null"/> for the platform's default. Or <c>PRODUCT_LOCATION_INVALID</c> when the choice is
    /// missing, not allowed, or (for a client order) no longer offered by the platform, <c>PRODUCT_NOT_FOUND</c>, and for a client
    /// order the codes of <see cref="ListChoicesAsync"/>.
    /// </returns>
    public async Task<Result<string?>> ResolveAsync(
        int productId, string? requested, LocationResolutionMode mode, CancellationToken ct)
    {
        var product = mode == LocationResolutionMode.StaffImport
            ? await FindAnyAsync(productId, ct)
            : await FindOnSaleAsync(productId, ct);
        if (product.IsFailure)
        {
            return Result<string?>.FailureCode(product.ErrorCode!);
        }

        string? location;
        try
        {
            location = Product.ResolveLocation(product.Value!.LocationIds, requested);
        }
        catch (DomainRuleException ex)
        {
            return Result<string?>.FailureCode(ex.Code);
        }

        // A fixed location was set by staff, and an imported server already stands where it is; only a client's new choice is
        // checked against what the platform offers right now.
        if (mode == LocationResolutionMode.StaffImport || !Product.LetsClientChooseLocation(product.Value!.LocationIds))
        {
            return Result<string?>.Success(location);
        }

        var offered = await ListOfferedAsync(product.Value!, ct);
        if (offered.IsFailure)
        {
            return Result<string?>.FailureCode(offered.ErrorCode!);
        }

        return offered.Value!.Any(l => string.Equals(l.Id, location, StringComparison.Ordinal))
            ? Result<string?>.Success(location)
            : Result<string?>.FailureCode(HostpanelErrorCodes.PRODUCT_LOCATION_INVALID);
    }

    /// <summary>Reads a product whatever its status.</summary>
    /// <param name="productId">The product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The product, or <see langword="null"/> when there is none.</returns>
    private async Task<ProductDto?> FindAsync(int productId, CancellationToken ct)
    {
        var products = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(new GetProductsByIdsQuery([productId]), ct);
        return products.Value?.FirstOrDefault();
    }

    /// <summary>Reads a product whatever its status, refusing one that does not exist.</summary>
    /// <param name="productId">The product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The product, or <c>PRODUCT_NOT_FOUND</c>.</returns>
    private async Task<Result<ProductDto>> FindAnyAsync(int productId, CancellationToken ct)
    {
        var product = await FindAsync(productId, ct);
        return product is null
            ? Result<ProductDto>.FailureCode(HostpanelErrorCodes.PRODUCT_NOT_FOUND)
            : Result<ProductDto>.Success(product);
    }

    /// <summary>Reads a product and refuses one that does not exist or is not on sale.</summary>
    /// <param name="productId">The product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The product, <c>PRODUCT_NOT_FOUND</c> or <c>PRODUCT_NOT_AVAILABLE</c>.</returns>
    private async Task<Result<ProductDto>> FindOnSaleAsync(int productId, CancellationToken ct)
    {
        var product = await FindAnyAsync(productId, ct);
        if (product.IsFailure)
        {
            return product;
        }

        return product.Value!.Status == ProductStatus.Active
            ? product
            : Result<ProductDto>.FailureCode(HostpanelErrorCodes.PRODUCT_NOT_AVAILABLE);
    }

    /// <summary>
    /// Asks the platform behind the product's server group for its locations and keeps the ones the product allows that offer its plan.
    /// </summary>
    /// <param name="product">The product, allowing at least one location.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The offered locations in the product's order, or a failure code as <see cref="ListChoicesAsync"/> documents.</returns>
    private async Task<Result<IReadOnlyList<VirtualServerLocationDto>>> ListOfferedAsync(ProductDto product, CancellationToken ct)
    {
        var listed = await ListPlatformAsync(product, ct);
        if (listed.IsFailure)
        {
            return listed;
        }

        var plan = product.PackageName ?? string.Empty;
        IReadOnlyList<VirtualServerLocationDto> offered = product.LocationIds
            .Select(id => listed.Value!.FirstOrDefault(l => string.Equals(l.Id, id, StringComparison.Ordinal)))
            .OfType<VirtualServerLocationDto>()
            .Where(l => l.AvailablePlans is null || l.AvailablePlans.Contains(plan, StringComparer.Ordinal))
            .ToList();
        return Result<IReadOnlyList<VirtualServerLocationDto>>.Success(offered);
    }

    /// <summary>Asks the platform behind the product's server group for every location it lists.</summary>
    /// <param name="product">The product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The platform's locations, or a failure code as <see cref="ListChoicesAsync"/> documents.</returns>
    private async Task<Result<IReadOnlyList<VirtualServerLocationDto>>> ListPlatformAsync(ProductDto product, CancellationToken ct)
    {
        if (product.ServerGroupId is not { } groupId)
        {
            return Result<IReadOnlyList<VirtualServerLocationDto>>.FailureCode(HostpanelErrorCodes.NO_ELIGIBLE_SERVER);
        }

        var server = await _servers.SelectFromGroupAsync(groupId, await _gateways.SupportedModulesAsync(ct), ct);
        if (server is null)
        {
            return Result<IReadOnlyList<VirtualServerLocationDto>>.FailureCode(HostpanelErrorCodes.NO_ELIGIBLE_SERVER);
        }

        return await PanelCall.RunAsync(
            () => _gateways.CreateFor(server).ListLocationsAsync(ct),
            _logger, "Listing the locations of a product's virtual server platform", PanelCall.NoServiceId, server.Id, ct,
            HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
    }
}
