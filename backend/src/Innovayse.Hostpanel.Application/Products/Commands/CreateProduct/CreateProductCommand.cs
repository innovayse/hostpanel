using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Application.Products.Commands.CreateProduct;

/// <summary>Command to create a new product in a product group.</summary>
/// <param name="GroupId">FK to the parent product group.</param>
/// <param name="Name">Product display name.</param>
/// <param name="Description">Optional description.</param>
/// <param name="Website">Optional website URL for the product's landing page.</param>
/// <param name="Slug">Optional URL-friendly slug for the product.</param>
/// <param name="PackageName">Optional hosting package name used for provisioning.</param>
/// <param name="Type">Product type; <see cref="ProductType.Digital"/> for a good a fulfilment plugin delivers.</param>
/// <param name="Prices">
/// The product's prices, one entry per currency it sells in; at least one. When absent the two
/// legacy fields supply one entry in the base currency.
/// </param>
/// <param name="ServerGroupId">Optional FK to the server group for provisioning.</param>
/// <param name="MonthlyPrice">
/// Legacy single-currency monthly price, sent by the pre-multi-currency admin form. Exists for
/// one release; read only when <paramref name="Prices"/> is absent, as the base-currency price.
/// </param>
/// <param name="AnnualPrice">
/// Legacy single-currency annual price, sent by the pre-multi-currency admin form. Exists for
/// one release; read only when <paramref name="Prices"/> is absent, as the base-currency price.
/// </param>
/// <param name="IsFeatured">
/// Whether this is the group's recommended plan. When true the handler clears the flag on the
/// group's other products, so at most one stays featured.
/// </param>
/// <param name="SortOrder">Position inside the group, lowest first; <c>0</c> by default.</param>
/// <param name="Sku">
/// Optional stock-keeping unit a fulfilment plugin keys on, in any case; stored normalised (trimmed,
/// upper case) and unique across products. Null or blank creates the product without one.
/// </param>
/// <param name="Metadata">
/// Optional JSON object of at most <see cref="Product.MaxMetadataBytes"/> bytes telling a fulfilment
/// plugin what to deliver; stored compact. Null or blank creates the product without one.
/// </param>
/// <param name="GracePeriodDays">
/// Days a service stays usable after its due date before it is suspended, from
/// <see cref="Product.MinGracePeriodDays"/> to <see cref="Product.MaxGracePeriodDays"/>; null keeps
/// <see cref="Product.DefaultGracePeriodDays"/>.
/// </param>
/// <param name="IsHidden">
/// Whether the product is created hidden (<see cref="ProductStatus.Inactive"/>): left off the public
/// catalogue and the order form. <c>false</c> by default, which creates it active.
/// </param>
/// <param name="IsDigitalService">
/// Whether the product is an electronic service for VAT (see <see cref="Product.IsDigitalService"/>). <c>false</c> by default.
/// </param>
/// <param name="MaxActiveServices">
/// How many services of the product may be live at once, counting orders not yet fulfilled; null or 0 is unlimited.
/// </param>
/// <param name="OnePerClient">Whether a client may hold only one live service of the product.</param>
/// <param name="Trial">
/// Optional free-trial settings of the product. Null creates the product with the trial off and the
/// default settings (<see cref="ProductTrial.Default"/>).
/// </param>
/// <param name="ImageId">
/// Optional id of the image a virtual server of the product is created from, as the platform lists it. Null or blank creates the
/// product without one.
/// </param>
/// <param name="RebuildImageIds">
/// Optional ids of the images a client may rebuild a virtual server of the product from. Null or empty allows every image the platform
/// lists.
/// </param>
public sealed record CreateProductCommand(
    int GroupId,
    string Name,
    string? Description,
    string? Website,
    string? Slug,
    string? PackageName,
    ProductType Type,
    IReadOnlyList<ProductPriceDto>? Prices,
    int? ServerGroupId,
    decimal? MonthlyPrice = null,
    decimal? AnnualPrice = null,
    bool IsFeatured = false,
    int SortOrder = 0,
    string? Sku = null,
    string? Metadata = null,
    int? GracePeriodDays = null,
    bool IsHidden = false,
    bool IsDigitalService = false,
    int? MaxActiveServices = null,
    bool OnePerClient = false,
    ProductTrialDto? Trial = null,
    string? ImageId = null,
    IReadOnlyList<string>? RebuildImageIds = null);
