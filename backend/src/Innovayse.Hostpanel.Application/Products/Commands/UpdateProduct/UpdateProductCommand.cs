using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Domain.Products;

namespace Innovayse.Hostpanel.Application.Products.Commands.UpdateProduct;

/// <summary>Command to update an existing product's details and prices.</summary>
/// <param name="Id">
/// Product primary key; wins over any id in the body. A value type, so it is left non-nullable:
/// unlike a bound string, a missing <c>int</c> in the body simply binds to <c>0</c> rather than
/// being treated as a required member, and the route overlay (<c>command with { Id = id }</c>)
/// replaces it before the handler ever sees that default.
/// </param>
/// <param name="Name">New display name.</param>
/// <param name="Description">New description.</param>
/// <param name="Website">Website URL for the product's landing page, or null to clear.</param>
/// <param name="Slug">URL-friendly slug, or null to clear.</param>
/// <param name="PackageName">Hosting package name, or null to clear.</param>
/// <param name="Prices">
/// The product's prices after the update, one entry per currency it sells in. The list is the
/// whole truth: a currency left out is removed, and an empty list leaves the product unsellable.
/// When absent the two legacy fields supply one entry in the base currency.
/// </param>
/// <param name="ServerGroupId">Optional FK to the server group, or null to clear.</param>
/// <param name="MonthlyPrice">
/// Legacy single-currency monthly price, sent by the pre-multi-currency admin form. Exists for
/// one release; read only when <paramref name="Prices"/> is absent, as the base-currency price.
/// </param>
/// <param name="AnnualPrice">
/// Legacy single-currency annual price, sent by the pre-multi-currency admin form. Exists for
/// one release; read only when <paramref name="Prices"/> is absent, as the base-currency price.
/// </param>
/// <param name="IsFeatured">
/// Whether this is the group's recommended plan; null keeps the stored value. When true the
/// handler clears the flag on the group's other products, so at most one stays featured.
/// </param>
/// <param name="SortOrder">Position inside the group, lowest first; null keeps the stored value.</param>
/// <param name="Sku">
/// The stock-keeping unit a fulfilment plugin keys on, in any case; stored normalised and unique
/// across products. Null keeps the stored SKU and an empty string clears it, so a form that does not
/// know the field yet never wipes it.
/// </param>
/// <param name="Metadata">
/// A JSON object of at most <see cref="Product.MaxMetadataBytes"/> bytes telling a fulfilment plugin
/// what to deliver. Null keeps the stored bag and an empty string clears it.
/// </param>
/// <param name="GracePeriodDays">
/// Days a service stays usable after its due date before it is suspended, from
/// <see cref="Product.MinGracePeriodDays"/> to <see cref="Product.MaxGracePeriodDays"/>; null keeps
/// the stored value.
/// </param>
/// <param name="IsHidden">
/// Whether the product is hidden (<see cref="Domain.Products.Enums.ProductStatus.Inactive"/>): left off the
/// public catalogue and the order form, while services already on it keep renewing. <c>true</c> hides it,
/// <c>false</c> makes it active again, and null keeps the stored status, so a caller that does not know
/// the field never changes it.
/// </param>
/// <param name="IsDigitalService">
/// Whether the product is an electronic service for VAT (see <see cref="Product.IsDigitalService"/>). Null keeps the stored
/// value, so a caller that does not know the field never changes it.
/// </param>
/// <param name="MaxActiveServices">
/// How many services of the product may be live at once, counting orders not yet fulfilled. 0 makes it unlimited,
/// and null keeps the stored cap.
/// </param>
/// <param name="OnePerClient">
/// Whether a client may hold only one live service of the product; null keeps the stored setting.
/// </param>
/// <param name="Trial">
/// The free-trial settings of the product. Null keeps the stored settings, so a caller that does not know
/// the field never changes them.
/// </param>
/// <param name="LicenceProductId">
/// The vendor's licence product a <c>Licence</c> product sells. Null keeps the stored one; a blank value clears it.
/// </param>
/// <param name="ImageId">
/// Id of the image a virtual server of the product is created from, as the platform lists it. Null keeps the stored image and an
/// empty string clears it.
/// </param>
/// <param name="RebuildImageIds">
/// Ids of the images a client may rebuild a virtual server of the product from. Null keeps the stored list and an empty list clears
/// it, which allows every image the platform lists.
/// </param>
/// <param name="LocationIds">
/// Ids of the locations a virtual server of the product may be created in. Null keeps the stored list and an empty list clears it,
/// which leaves the location to the platform's default; one fixes it, more lets the client choose at order time.
/// </param>
/// <param name="PanelOptions">
/// The choices handed to the provisioning panel's plugin with every create, by the keys the plugin documents. Null keeps the
/// stored options and an empty map clears them.
/// </param>
/// <param name="ClientMayReinstall">Whether a client may reinstall a service of the product; null keeps the stored setting.</param>
/// <param name="AllowClientForcePowerOff">Whether a client may cut the power of a virtual server of the product at once; null keeps the stored setting.</param>
/// <param name="ProvisionAsReseller">
/// Whether a service of the product is provisioned as a reseller account; null keeps the stored setting. A product that is a reseller product
/// after the update must have a server group whose panel plugin declares reseller support (<c>PRODUCT_RESELLER_NOT_SUPPORTED</c> otherwise).
/// </param>
/// <param name="CertificateServerId">
/// The certificate authority account an <c>Ssl</c> product orders its certificates on, chosen by the operator from the product's
/// server group. Null leaves it unset (the stored one is kept); ignored for every other type.
/// </param>
public sealed record UpdateProductCommand(
    int Id,
    string Name,
    string? Description,
    string? Website,
    string? Slug,
    string? PackageName,
    IReadOnlyList<ProductPriceDto>? Prices,
    int? ServerGroupId,
    decimal? MonthlyPrice = null,
    decimal? AnnualPrice = null,
    bool? IsFeatured = null,
    int? SortOrder = null,
    string? Sku = null,
    string? Metadata = null,
    int? GracePeriodDays = null,
    bool? IsHidden = null,
    bool? IsDigitalService = null,
    int? MaxActiveServices = null,
    bool? OnePerClient = null,
    ProductTrialDto? Trial = null,
    string? ImageId = null,
    IReadOnlyList<string>? RebuildImageIds = null,
    IReadOnlyList<string>? LocationIds = null,
    string? LicenceProductId = null,
    IReadOnlyDictionary<string, string>? PanelOptions = null,
    bool? ClientMayReinstall = null,
    bool? AllowClientForcePowerOff = null,
    bool? ProvisionAsReseller = null,
    int? CertificateServerId = null)
{
    /// <summary>
    /// Gets a value indicating whether a removed plugin offer is offered again by this save. Set only by the plugin sales
    /// API, never read from a request body.
    /// </summary>
    [JsonIgnore]
    public bool RestoresOffer { get; init; }
}
