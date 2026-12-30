using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Application.Products.Common;

/// <summary>
/// Represents a product in the staff list. Carries the provisioning and fulfilment fields, so it is
/// never answered to the storefront (which reads <see cref="CatalogProductDto"/>).
/// </summary>
/// <param name="Id">Primary key.</param>
/// <param name="GroupId">Parent product group ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Optional description.</param>
/// <param name="Website">Optional website URL for the product's landing page.</param>
/// <param name="Slug">Optional URL-friendly slug.</param>
/// <param name="PackageName">Optional hosting package name used for provisioning.</param>
/// <param name="Type">Product type.</param>
/// <param name="Status">Current status.</param>
/// <param name="Pricing">Monthly and annual pricing in the caller's currency.</param>
/// <param name="Prices">Every stored price, one entry per currency the product sells in.</param>
/// <param name="ServerGroupId">Optional FK to the server group for provisioning.</param>
/// <param name="IsFeatured">Whether the product is the group's recommended plan.</param>
/// <param name="SortOrder">Operator-defined position inside the group, lowest first.</param>
/// <param name="Sku">The normalised stock-keeping unit a fulfilment plugin keys on, or null when none is set.</param>
/// <param name="Metadata">The metadata bag as JSON object text, or null when none is set.</param>
/// <param name="GracePeriodDays">Days a service stays usable after its due date before it is suspended.</param>
/// <param name="IsDigitalService">Whether the product is an electronic service for VAT, taxed at the rate of the client's country when sold to a consumer in another EU member state.</param>
/// <param name="MaxActiveServices">How many services of the product may be live at once, or null when unlimited.</param>
/// <param name="OnePerClient">Whether a client may hold only one live service of the product.</param>
/// <param name="PanelOptions">The choices handed to the provisioning panel's plugin with every create, by the keys the plugin documents.</param>
/// <param name="ClientMayReinstall">Whether a client may reinstall a service of the product from the client area.</param>
/// <param name="AllowClientForcePowerOff">Whether a client may cut the power of a virtual server of the product at once, without a guest shutdown.</param>
/// <param name="ProvisionAsReseller">Whether a service of the product is provisioned as a reseller account on the panel instead of an ordinary account.</param>
/// <param name="Trial">The free-trial settings; the trial is off for a product that has none.</param>
/// <param name="ImageId">The id of the image a virtual server of the product is created from, or null when it names none.</param>
/// <param name="RebuildImageIds">The ids of the images a client may rebuild from; empty means every image the platform lists.</param>
/// <param name="LocationIds">
/// The ids of the locations a virtual server of the product may be created in: empty for the platform's default, one fixed, or more
/// for the client to choose from.
/// </param>
/// <param name="LicenceProductId">The vendor product a <c>Licence</c> product sells through its licence provider plugin, or null for any other type.</param>
/// <param name="CertificateServerId">The certificate authority account an <c>Ssl</c> product orders on, or null when none is chosen.</param>
/// <param name="IsOneTime">Whether the product is bought once and never renewed; its price is the monthly one.</param>
public sealed record ProductDto(
    int Id,
    int GroupId,
    string Name,
    string? Description,
    string? Website,
    string? Slug,
    string? PackageName,
    ProductType Type,
    ProductStatus Status,
    ProductPricingDto Pricing,
    IReadOnlyList<ProductPriceDto> Prices,
    int? ServerGroupId,
    bool IsFeatured,
    int SortOrder,
    string? Sku,
    string? Metadata,
    int GracePeriodDays,
    bool IsDigitalService,
    int? MaxActiveServices,
    bool OnePerClient,
    ProductTrialDto Trial,
    string? ImageId,
    IReadOnlyList<string> RebuildImageIds,
    IReadOnlyList<string> LocationIds,
    string? LicenceProductId = null,
    IReadOnlyDictionary<string, string>? PanelOptions = null,
    bool ClientMayReinstall = false,
    bool AllowClientForcePowerOff = false,
    bool ProvisionAsReseller = false,
    int? CertificateServerId = null,
    bool IsOneTime = false);
