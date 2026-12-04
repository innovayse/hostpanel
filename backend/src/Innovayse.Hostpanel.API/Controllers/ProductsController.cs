using Innovayse.Hostpanel.Application.Products.Commands.CreateProduct;
using Innovayse.Hostpanel.Application.Products.Commands.UpdateProduct;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetActiveDomainProduct;
using Innovayse.Hostpanel.Application.Products.Queries.GetOrderableProductOptions;
using Innovayse.Hostpanel.Application.Products.Queries.GetProducts;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductTrialDefaults;
using Innovayse.Hostpanel.Application.Products.Queries.ListCatalogProducts;
using Innovayse.Hostpanel.Application.Products.Queries.ListProducts;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Queries.GetProductOrderRequirements;
using Innovayse.Hostpanel.Application.Provisioning.Queries.ListProductLocationNames;
using Innovayse.Hostpanel.Application.Provisioning.Queries.ListProductLocations;
using Innovayse.Hostpanel.Shared.Authorization;
using Innovayse.Hostpanel.Shared.Controllers;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Innovayse.Hostpanel.API.Controllers;

/// <summary>The catalogue's products: the storefront's plans and the admin panel's editable rows.</summary>
[Route("api/products")]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
public sealed class ProductsController : BaseApiController
{
    /// <summary>Wolverine bus every action dispatches through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the controller.</summary>
    /// <param name="bus">Wolverine bus every action dispatches through.</param>
    public ProductsController(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>
    /// The staff view of the products, optionally filtered by group or active status, priced in the
    /// caller's currency. Carries the provisioning fields, so it is for staff only.
    /// </summary>
    /// <param name="query">The group/active filters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the products; 400 when a filter is refused; 401 without a session; 403 for a caller who is not an admin; 429 when the rate limit is hit.</returns>
    [HttpGet]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType(typeof(IReadOnlyList<ProductDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListAsync([FromQuery] GetProductsQuery query, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(query, ct);
        return HandleResult(outcome);
    }

    /// <summary>The free-trial defaults and bounds the admin product form is built from.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the defaults and bounds; 401 without a session; 403 for a caller who is not an admin; 429 when the rate limit is hit.</returns>
    [HttpGet("trial-defaults")]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType(typeof(ProductTrialDefaultsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetTrialDefaultsAsync(CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<ProductTrialDefaultsDto>>(new GetProductTrialDefaultsQuery(), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// One page of the staff view of the products in the operator's order, narrowed by a search text, a group, a type and a
    /// status, priced in the caller's currency. Every product is listed, the unsellable ones included. Carries the
    /// provisioning fields, so it is for staff only.
    /// </summary>
    /// <param name="query">The page, page size, search and filters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the page; 400 when a value is refused; 401 without a session; 403 for a caller who is not an admin; 429 when the rate limit is hit.</returns>
    [HttpGet("/api/admin/products")]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType(typeof(PaginatedList<ProductDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListPageAsync([FromQuery] ListProductsQuery query, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<PaginatedList<ProductDto>>>(query, ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// The storefront catalogue: active products the caller can buy, priced in their currency, with
    /// each product's SKU and no provisioning field. Anonymous: the storefront renders it before anyone
    /// has signed in.
    /// </summary>
    /// <param name="query">The group, several-group and single-product filters and the requested currency.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the products; 400 when a filter is refused; 429 when the rate limit is hit.</returns>
    [HttpGet("/api/public/products")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<CatalogProductDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListCatalogAsync([FromQuery] ListCatalogProductsQuery query, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<CatalogProductDto>>>(query, ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// The product a domain order line is placed against: the active product whose type is
    /// <c>Domain</c>. Anonymous: the storefront needs it before sign-in to put a domain in the cart. It is read
    /// by type, not from the priced catalogue, because a domain is priced from the extension table and the
    /// product itself carries no price the catalogue would list it by.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the product's id (the name is not published); 503 with <c>DOMAIN_PRODUCT_NOT_CONFIGURED</c> when this installation
    /// sells no domain product; 429 when the rate limit is hit.
    /// </returns>
    [HttpGet("/api/public/products/domain")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(DomainProductDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetDomainProductAsync(CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<DomainProductDto>>(new GetActiveDomainProductQuery(), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// The option groups a client is offered when ordering an active product, with their options; groups
    /// with no option are left out. Anonymous: the order screen reads it before anyone has signed in.
    /// </summary>
    /// <param name="id">Product primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the groups in display order; 400 when the id is refused; 404 with <c>PRODUCT_NOT_FOUND</c>
    /// when the product does not exist or is not active; 429 when the rate limit is hit.
    /// </returns>
    [HttpGet("/api/public/products/{id:int}/options")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<ProductOptionGroupDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListOrderableOptionsAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<ProductOptionGroupDto>>>(
            new GetOrderableProductOptionsQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// The locations a client may choose when ordering an active virtual server product: the product's allowed set as its platform
    /// still offers it for the product's plan. Empty when the product does not let the client choose (it allows no location or one
    /// fixed one). Anonymous: the order screen reads it before anyone has signed in.
    /// </summary>
    /// <param name="id">Product primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the locations in the product's order; 400 when the id is refused or with <c>PRODUCT_NOT_AVAILABLE</c> when the product
    /// is not on sale; 404 with <c>PRODUCT_NOT_FOUND</c>; 409 with a panel code the platform refused with; 502 with
    /// <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>; 503 with <c>NO_ELIGIBLE_SERVER</c> when the product's server group has no
    /// platform server, or <c>PANEL_PLUGIN_UNAVAILABLE</c>; 429 when the rate limit is hit.
    /// </returns>
    [HttpGet("/api/public/products/{id:int}/locations")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<VirtualServerLocationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListOrderableLocationsAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<VirtualServerLocationDto>>>(
            new ListProductLocationsQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// Names every location a virtual server product allows, whatever its status and however many it allows (staff view): the names
    /// the service and order screens show a stored location as, and the choices of an existing server's import.
    /// </summary>
    /// <param name="id">Product primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the locations in the product's order, a location the platform no longer lists named by its id, empty when the product
    /// allows none; 400 when the id is refused; 401 without a session; 403 for a caller who is not an admin; 404 with
    /// <c>PRODUCT_NOT_FOUND</c>; 409 with a panel code the platform refused with; 502 with <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>;
    /// 503 with <c>NO_ELIGIBLE_SERVER</c> or <c>PANEL_PLUGIN_UNAVAILABLE</c>; 429 when the rate limit is hit.
    /// </returns>
    [HttpGet("{id:int}/locations")]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType(typeof(IReadOnlyList<VirtualServerLocationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListLocationNamesAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<VirtualServerLocationDto>>>(
            new ListProductLocationNamesQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// What an order for an active product must carry beyond the product and its billing cycle, as its platform asks for it: today
    /// whether the platform creates a server only with an SSH public key. Anonymous: the order screen reads it before anyone has
    /// signed in. The products stay plugin-agnostic, so this is read from the platform's plugin, not from the product row.
    /// </summary>
    /// <param name="id">Product primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the requirements; 400 when the id is refused; 404 with <c>PRODUCT_NOT_FOUND</c>; 429 when the rate limit is hit.</returns>
    [HttpGet("/api/public/products/{id:int}/order-requirements")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ProductOrderRequirementsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOrderRequirementsAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<ProductOrderRequirementsDto>>(new GetProductOrderRequirementsQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Creates a new product in a product group.</summary>
    /// <param name="command">The product's details and prices.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 201 with the new product's id; 400 when a field is refused (a malformed SKU, metadata that is
    /// not a JSON object or is over the size cap, a grace period out of range) or with <c>PRODUCT_RESELLER_NOT_SUPPORTED</c> when reseller
    /// accounts are asked of a panel whose plugin does not support them; 404 with
    /// <c>PRODUCT_GROUP_NOT_FOUND</c>; 409 with <c>PRODUCT_SKU_ALREADY_IN_USE</c> when another product
    /// holds the SKU, or <c>INSTANCE_PRODUCT_LIMIT_REACHED</c> when the installation holds as many products as <c>Limits:MaxProducts</c>
    /// allows; 401 without a session; 403 for a caller who is not an admin; 429 when the rate
    /// limit is hit.
    /// </returns>
    [HttpPost]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType(typeof(int), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreateAsync([FromBody] CreateProductCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<int>>(command, ct);
        return HandleResult(outcome, id => CreatedResult($"/api/products/{id}", id));
    }

    /// <summary>Updates an existing product's details and prices.</summary>
    /// <param name="id">Product primary key; wins over any id in the body.</param>
    /// <param name="command">The product's new details and prices.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 204 on success; 400 when a field is refused (a malformed SKU, metadata that is not a JSON object
    /// or is over the size cap, a grace period out of range) or with <c>PRODUCT_RESELLER_NOT_SUPPORTED</c> when reseller accounts are asked of
    /// a panel whose plugin does not support them; 404 with <c>PRODUCT_NOT_FOUND</c>; 409
    /// with <c>PRODUCT_SKU_ALREADY_IN_USE</c> when another product holds the SKU; 401 without a session;
    /// 403 for a caller who is not an admin; 429 when the rate limit is hit.
    /// </returns>
    [HttpPut("{id:int}")]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> UpdateAsync(
        int id, [FromBody] UpdateProductCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(command with { Id = id }, ct);
        return HandleResult(outcome);
    }
}
