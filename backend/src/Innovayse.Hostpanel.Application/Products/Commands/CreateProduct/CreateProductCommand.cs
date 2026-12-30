using System.Text.Json.Serialization;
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
/// <param name="LicenceProductId">
/// Optional id of the vendor's licence product a <c>Licence</c> product sells, as the licence plugin lists it. Null or blank leaves it
/// unset.
/// </param>
/// <param name="ImageId">
/// Optional id of the image a virtual server of the product is created from, as the platform lists it. Null or blank creates the
/// product without one.
/// </param>
/// <param name="RebuildImageIds">
/// Optional ids of the images a client may rebuild a virtual server of the product from. Null or empty allows every image the platform
/// lists.
/// </param>
/// <param name="LocationIds">
/// Optional ids of the locations a virtual server of the product may be created in, as the platform lists them. Null or empty leaves
/// the location to the platform's default, one fixes it, more lets the client choose at order time.
/// </param>
/// <param name="PanelOptions">Optional choices handed to the provisioning panel's plugin with every create, by the keys the plugin documents.</param>
/// <param name="ClientMayReinstall">Whether a client may reinstall a service of the product from the client area; off by default.</param>
/// <param name="AllowClientForcePowerOff">Whether a client may cut the power of a virtual server of the product at once; off by default.</param>
/// <param name="ProvisionAsReseller">
/// Whether a service of the product is provisioned as a reseller account instead of an ordinary one; off by default. Allowed only when every
/// server of the product's server group is on a panel whose plugin declares reseller support (<c>PRODUCT_RESELLER_NOT_SUPPORTED</c> otherwise).
/// </param>
/// <param name="CertificateServerId">
/// The certificate authority account an <c>Ssl</c> product orders its certificates on, chosen by the operator from the product's
/// server group. Null leaves it unset; ignored for every other type.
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
    IReadOnlyList<string>? RebuildImageIds = null,
    IReadOnlyList<string>? LocationIds = null,
    string? LicenceProductId = null,
    IReadOnlyDictionary<string, string>? PanelOptions = null,
    bool ClientMayReinstall = false,
    bool AllowClientForcePowerOff = false,
    bool ProvisionAsReseller = false,
    int? CertificateServerId = null)
{
    /// <summary>
    /// Gets the plugin that owns the new product and sells it once, or <see langword="null"/>. Set only by the plugin sales
    /// API, never read from a request body, so no HTTP caller can claim a product for a plugin.
    /// </summary>
    [JsonIgnore]
    public PluginSale? Sale { get; init; }
}
