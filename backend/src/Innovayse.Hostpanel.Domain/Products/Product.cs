using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Products.Events;
using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Products;

/// <summary>
/// A product in the catalogue that clients can order as a service.
/// Belongs to a <see cref="ProductGroup"/>.
/// Stored in the <c>Products</c> table.
/// </summary>
public sealed class Product : BaseEntity, IAggregateRoot
{
    /// <summary>Longest a website URL may be: matches the <c>Products.Website</c> column.</summary>
    public const int WebsiteMaxLength = 500;

    /// <summary>Longest an image id may be: matches the <c>Products.ImageId</c> column and far above any platform's.</summary>
    public const int ImageIdMaxLength = 200;

    /// <summary>The most images a product may list for a rebuild.</summary>
    public const int MaxRebuildImages = 100;

    /// <summary>The longest location id a product keeps, as the platform's location catalogue writes it.</summary>
    public const int LocationIdMaxLength = 200;

    /// <summary>The most locations a product may allow.</summary>
    public const int MaxLocations = 100;

    /// <summary>Longest a licence provider's product id may be: matches the <c>Products.LicenceProductId</c> column.</summary>
    public const int LicenceProductIdMaxLength = 200;

    /// <summary>The grace period a product starts with, in days.</summary>
    public const int DefaultGracePeriodDays = 7;

    /// <summary>The shortest grace period accepted, in days: none at all.</summary>
    public const int MinGracePeriodDays = 0;

    /// <summary>The longest grace period accepted, in days.</summary>
    public const int MaxGracePeriodDays = 365;

    /// <summary>
    /// The largest metadata bag accepted, in UTF-8 bytes of the text as sent (16 KB). The bag tells a
    /// fulfilment plugin what to deliver; anything larger is content, not a delivery hint.
    /// </summary>
    public const int MaxMetadataBytes = 16 * 1024;

    /// <summary>Gets the FK to the <see cref="ProductGroup"/> this product belongs to.</summary>
    public int GroupId { get; private set; }

    /// <summary>Gets the product display name.</summary>
    public string Name { get; private set; } = string.Empty;

    /// <summary>Gets the optional description.</summary>
    public string? Description { get; private set; }

    /// <summary>Gets the optional website URL for this product's landing page.</summary>
    public string? Website { get; private set; }

    /// <summary>Gets the optional URL-friendly slug for this product.</summary>
    public string? Slug { get; private set; }

    /// <summary>Gets the optional hosting package name used for provisioning (e.g. "starter", "pro").</summary>
    public string? PackageName { get; private set; }

    /// <summary>
    /// Gets the stored form of <see cref="PanelOptions"/>, a JSON object, or <see langword="null"/> when the product has none.
    /// </summary>
    public string? PanelOptionsJson { get; private set; }

    /// <summary>Gets the choices handed to the provisioning panel's plugin with every create (see <see cref="ProductPanelOptions"/>).</summary>
    public ProductPanelOptions PanelOptions => ProductPanelOptions.Parse(PanelOptionsJson);

    /// <summary>
    /// Gets a value indicating whether a client may reinstall a service of this product from the client area. Off by default:
    /// a reinstall wipes the account's data, so the operator opts a product in.
    /// </summary>
    public bool ClientMayReinstall { get; private set; }

    /// <summary>
    /// Gets a value indicating whether a client may cut the power of a virtual server of this product at once, without a guest
    /// shutdown. Off by default: it risks the guest's data, so the operator opts a product in. The operator may always do it.
    /// </summary>
    public bool AllowClientForcePowerOff { get; private set; }

    /// <summary>
    /// Gets a value indicating whether a service of this product is provisioned as a reseller account (one that may own user
    /// accounts) on the panel instead of an ordinary account. Off by default; only meaningful for a product on a panel whose
    /// plugin supports resellers, which the product commands check.
    /// </summary>
    public bool ProvisionAsReseller { get; private set; }

    /// <summary>
    /// Gets the id of the operating system image a virtual server of this product is created from, as the platform lists it, or
    /// <see langword="null"/> when the product names none (a hosting product, or a virtual server product made before images were
    /// chosen, which the platform then creates without one).
    /// </summary>
    public string? ImageId { get; private set; }

    /// <summary>Backing field for the images a client may rebuild a virtual server of this product from.</summary>
    private List<string> _rebuildImageIds = [];

    /// <summary>
    /// Gets the ids of the images a client may rebuild a virtual server of this product from; empty means every image the platform
    /// lists, which is what a product has until an operator restricts it.
    /// </summary>
    public IReadOnlyList<string> RebuildImageIds => _rebuildImageIds.AsReadOnly();

    /// <summary>Backing field for the locations a virtual server of this product may be created in.</summary>
    private List<string> _locationIds = [];

    /// <summary>
    /// Gets the ids of the locations a virtual server of this product may be created in, as the platform's location catalogue lists
    /// them. Empty leaves the location to the platform's default, one fixes it, and more than one lets the client choose at order time.
    /// </summary>
    public IReadOnlyList<string> LocationIds => _locationIds.AsReadOnly();

    /// <summary>Gets a value indicating whether the client chooses the location at order time (the product allows more than one).</summary>
    public bool ClientChoosesLocation => LetsClientChooseLocation(_locationIds);

    /// <summary>Tells whether a client chooses the location of a product that allows the given locations: it does when there are several.</summary>
    /// <param name="allowed">The locations the product allows.</param>
    /// <returns><see langword="true"/> when more than one location is allowed.</returns>
    public static bool LetsClientChooseLocation(IReadOnlyCollection<string> allowed)
    {
        ArgumentNullException.ThrowIfNull(allowed);
        return allowed.Count > 1;
    }

    /// <summary>
    /// Gets the id of the licence product the vendor sells for this product, as the licence provider plugin lists it, or
    /// <see langword="null"/> when the product is not a <see cref="ProductType.Licence"/> product or none is chosen yet.
    /// </summary>
    public string? LicenceProductId { get; private set; }

    /// <summary>
    /// Gets the server (the certificate authority account) a <see cref="ProductType.Ssl"/> product orders its certificates on, as
    /// the operator chose it from the product's server group, or <see langword="null"/> when none is chosen yet. A certificate
    /// product's package name is a product of this one account, so the account is chosen, never left to automatic selection.
    /// </summary>
    public int? CertificateServerId { get; private set; }

    /// <summary>Gets the product type (hosting, VPS, domain, etc.).</summary>
    public ProductType Type { get; private set; }

    /// <summary>Gets the current status.</summary>
    public ProductStatus Status { get; private set; }

    /// <summary>Gets the monthly price.</summary>
    public decimal MonthlyPrice { get; private set; }

    /// <summary>Gets the annual price.</summary>
    public decimal AnnualPrice { get; private set; }

    /// <summary>Gets the optional FK to the server group used for provisioning.</summary>
    public int? ServerGroupId { get; private set; }

    /// <summary>
    /// Gets whether the operator marked this product as the group's recommended plan. The storefront
    /// shows a "Recommended" badge and a highlighted card for it. At most one product per group
    /// should carry the flag: the create and update handlers clear it on the group's other products
    /// when it is set here, and the storefront falls back to the first featured product in
    /// <see cref="SortOrder"/> order if legacy data ever holds more than one.
    /// </summary>
    public bool IsFeatured { get; private set; }

    /// <summary>
    /// Gets the operator-defined position inside the group, lowest first. Ties fall back to the
    /// product name, so the default of <c>0</c> keeps the previous alphabetical order.
    /// </summary>
    public int SortOrder { get; private set; }

    /// <summary>
    /// Gets the optional stock-keeping unit: the stable machine identifier a fulfilment plugin keys
    /// on. Always stored normalised (see <see cref="ProductSku.Normalize"/>); unique across products,
    /// which the handler checks because the rule spans aggregates.
    /// </summary>
    public string? Sku { get; private set; }

    /// <summary>
    /// Gets the optional free metadata bag, a JSON object kept in compact form, that tells a
    /// fulfilment plugin what to deliver (a licence tier, a credit amount, a plan code).
    /// </summary>
    public string? Metadata { get; private set; }

    /// <summary>
    /// Gets how many days a service of this product stays usable after its due date before it is
    /// suspended, from <see cref="MinGracePeriodDays"/> to <see cref="MaxGracePeriodDays"/>.
    /// </summary>
    public int GracePeriodDays { get; private set; } = DefaultGracePeriodDays;

    /// <summary>
    /// Gets whether the product is an electronic service in the sense of VAT (hosting, a licence, a domain that counts as one).
    /// A new invoice for a consumer in an EU member state other than the seller's is taxed at the rate of the client's country when
    /// every line of it is such a product. Separate from <see cref="IsDigital"/>, which says how the product is delivered.
    /// </summary>
    public bool IsDigitalService { get; private set; }

    /// <summary>Gets whether the product is offered as a free trial a client can start without paying.</summary>
    public bool TrialEnabled { get; private set; }

    /// <summary>Gets how long a free trial of this product lasts, in days.</summary>
    public int TrialDays { get; private set; } = ProductTrial.DefaultDays;

    /// <summary>Gets whether a trial of this product turns into a paid service at its end.</summary>
    public bool TrialAutoConvert { get; private set; } = true;

    /// <summary>Gets the stored reminder days of a trial: descending, comma separated; read them through <see cref="Trial"/>.</summary>
    public string TrialReminderDays { get; private set; } = ProductTrial.DefaultReminderDaysText;

    /// <summary>Gets how many days the invoice of a converted trial may stay unpaid before the service is ended.</summary>
    public int TrialGracePeriodDays { get; private set; } = ProductTrial.DefaultGracePeriodDays;

    /// <summary>Gets the free-trial settings of the product as one value.</summary>
    public ProductTrial Trial => new(
        TrialEnabled, TrialDays, TrialAutoConvert, ProductTrial.ParseReminderDays(TrialReminderDays), TrialGracePeriodDays);

    /// <summary>
    /// Gets how many services of this product may be live at once (not terminated, counting orders not yet
    /// fulfilled), or null when the product is unlimited. A new order is refused, and the public catalogue
    /// leaves the product out, once that many are live.
    /// </summary>
    public int? MaxActiveServices { get; private set; }

    /// <summary>
    /// Gets a value indicating whether a client may hold only one live (not terminated) service of this product,
    /// so a client who has one cannot order it again.
    /// </summary>
    public bool OnePerClient { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the product is bought once: its service is never renewed. Its price is kept as the
    /// monthly one.
    /// </summary>
    public bool IsOneTime { get; private set; }

    /// <summary>Gets the id of the plugin that owns the product through the sales API, or <see langword="null"/> for a product staff manage alone.</summary>
    public string? OwnerPluginId { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the product is a plugin's offer, a thing sold for the plugin to deliver: its services are
    /// no hosting, so no screen shows hosting tools for them. It stays true after the offer is retired.
    /// </summary>
    public bool IsPluginOffer => OwnerPluginId is not null;

    /// <summary>Gets the owning plugin's name of the offer, unique within that plugin; <see langword="null"/> when no plugin owns the product.</summary>
    public string? OfferKey { get; private set; }

    /// <summary>Gets a value indicating whether the owning plugin removed the offer. The product is retired and kept, for the orders and invoices that name it.</summary>
    public bool IsOfferRemoved { get; private set; }

    /// <summary>Gets the UTC timestamp when the product was created.</summary>
    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Backing list for per-currency prices.</summary>
    private readonly List<ProductPrice> _prices = [];

    /// <summary>Gets the stored prices, one per currency and cycle.</summary>
    /// <remarks>
    /// <see cref="MonthlyPrice"/> and <see cref="AnnualPrice"/> are the pre-multi-currency
    /// columns. They are kept for one release so a rollback has data to read: the handlers keep
    /// them mirroring the base-currency rows here, and the migration copied them into USD rows.
    /// </remarks>
    public IReadOnlyList<ProductPrice> Prices => _prices.AsReadOnly();

    /// <summary>
    /// Gets whether the product is a digital good: a fulfilment plugin delivers it and nothing is
    /// provisioned on a hosting account.
    /// </summary>
    public bool IsDigital => Type == ProductType.Digital;

    /// <summary>
    /// Gets whether the product is the one a domain order line hangs off: nothing is provisioned on it, so it has no
    /// package, server group or trial, and the extension price list prices the domain itself.
    /// </summary>
    public bool IsDomain => Type == ProductType.Domain;

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private Product() { }

    /// <summary>
    /// Creates a new active product and raises <see cref="ProductCreatedEvent"/>.
    /// </summary>
    /// <param name="groupId">FK to the parent product group.</param>
    /// <param name="name">Product display name.</param>
    /// <param name="description">Optional description.</param>
    /// <param name="website">Optional website URL for the product's landing page.</param>
    /// <param name="slug">Optional URL-friendly slug for the product.</param>
    /// <param name="packageName">Optional hosting package name used for provisioning.</param>
    /// <param name="type">Product type.</param>
    /// <param name="monthlyPrice">Monthly price (≥ 0).</param>
    /// <param name="annualPrice">Annual price (≥ 0).</param>
    /// <param name="now">The current moment (UTC), read by the caller; stamped on the domain event.</param>
    /// <param name="serverGroupId">Optional FK to the server group for provisioning.</param>
    /// <param name="isFeatured">Whether the product is the group's recommended plan.</param>
    /// <param name="sortOrder">Position inside the group, lowest first.</param>
    /// <returns>A new active <see cref="Product"/>.</returns>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductDomainShapeInvalid"/>: a <see cref="ProductType.Domain"/> product is given a package or a
    /// server group.
    /// </exception>
    public static Product Create(
        int groupId,
        string name,
        string? description,
        string? website,
        string? slug,
        string? packageName,
        ProductType type,
        decimal monthlyPrice,
        decimal annualPrice,
        DateTimeOffset now,
        int? serverGroupId = null,
        bool isFeatured = false,
        int sortOrder = 0)
    {
        EnsureDomainShape(type, packageName, serverGroupId);

        var product = new Product
        {
            GroupId = groupId,
            Name = name,
            Description = description,
            Website = website,
            Slug = slug,
            PackageName = packageName,
            Type = type,
            Status = ProductStatus.Active,
            MonthlyPrice = monthlyPrice,
            AnnualPrice = annualPrice,
            ServerGroupId = serverGroupId,
            IsFeatured = isFeatured,
            SortOrder = sortOrder,
        };
        product.AddDomainEvent(new ProductCreatedEvent(0, name, groupId, now));
        return product;
    }

    /// <summary>
    /// Updates the product name, description, website, prices, and server group.
    /// </summary>
    /// <param name="name">New display name.</param>
    /// <param name="description">New description.</param>
    /// <param name="website">New website URL, or null to clear.</param>
    /// <param name="slug">New URL-friendly slug, or null to clear.</param>
    /// <param name="packageName">New hosting package name, or null to clear.</param>
    /// <param name="monthlyPrice">New monthly price.</param>
    /// <param name="annualPrice">New annual price.</param>
    /// <param name="serverGroupId">Optional FK to the server group, or null to clear.</param>
    /// <param name="isFeatured">New recommended-plan flag, or null to keep the current one.</param>
    /// <param name="sortOrder">New position inside the group, or null to keep the current one.</param>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductDomainShapeInvalid"/>: a <see cref="ProductType.Domain"/> product is given a package or a
    /// server group.
    /// </exception>
    public void Update(
        string name,
        string? description,
        string? website,
        string? slug,
        string? packageName,
        decimal monthlyPrice,
        decimal annualPrice,
        int? serverGroupId,
        bool? isFeatured = null,
        int? sortOrder = null)
    {
        EnsureDomainShape(Type, packageName, serverGroupId);

        Name = name;
        Description = description;
        Website = website;
        Slug = slug;
        PackageName = packageName;
        MonthlyPrice = monthlyPrice;
        AnnualPrice = annualPrice;
        ServerGroupId = serverGroupId;
        if (isFeatured.HasValue)
        {
            IsFeatured = isFeatured.Value;
        }

        if (sortOrder.HasValue)
        {
            SortOrder = sortOrder.Value;
        }
    }

    /// <summary>Marks the product as its group's recommended plan.</summary>
    public void Feature() => IsFeatured = true;

    /// <summary>Removes the recommended-plan mark.</summary>
    public void Unfeature() => IsFeatured = false;

    /// <summary>Moves the product to a position inside its group.</summary>
    /// <param name="sortOrder">The new position, lowest first.</param>
    public void SetSortOrder(int sortOrder) => SortOrder = sortOrder;

    /// <summary>Whether <paramref name="days"/> is an acceptable grace period.</summary>
    /// <param name="days">The candidate grace period, in days.</param>
    /// <returns>
    /// <see langword="true"/> when <paramref name="days"/> is from <see cref="MinGracePeriodDays"/>
    /// to <see cref="MaxGracePeriodDays"/>, inclusive.
    /// </returns>
    public static bool IsValidGracePeriod(int days)
    {
        return days is >= MinGracePeriodDays and <= MaxGracePeriodDays;
    }

    /// <summary>Whether <paramref name="metadata"/> fits in <see cref="MaxMetadataBytes"/>.</summary>
    /// <param name="metadata">The candidate metadata text, measured as sent, before it is compacted.</param>
    /// <returns>
    /// <see langword="true"/> when the text is absent or its UTF-8 form is at most
    /// <see cref="MaxMetadataBytes"/> bytes long.
    /// </returns>
    public static bool IsWithinMetadataSize(string? metadata)
    {
        return metadata is null || Encoding.UTF8.GetByteCount(metadata) <= MaxMetadataBytes;
    }

    /// <summary>Whether <paramref name="metadata"/> is well-formed JSON whose root is an object.</summary>
    /// <param name="metadata">The candidate metadata text.</param>
    /// <returns>
    /// <see langword="true"/> for a JSON object; <see langword="false"/> for an array, a scalar,
    /// <c>null</c>, empty text or text that is not JSON.
    /// </returns>
    public static bool IsValidMetadata(string? metadata)
    {
        return ParseMetadataObject(metadata) is not null;
    }

    /// <summary>
    /// Sets or clears the SKU. The value is normalised first (see <see cref="ProductSku.Normalize"/>),
    /// so <c>" lic-pro "</c> is stored as <c>"LIC-PRO"</c>.
    /// </summary>
    /// <param name="sku">The new SKU in any case, or <see langword="null"/> or white space to clear it.</param>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductSkuInvalid"/>: the normalised SKU fails <see cref="ProductSku.IsValid"/>.
    /// </exception>
    public void SetSku(string? sku)
    {
        var normalized = ProductSku.Normalize(sku);
        if (normalized is not null && !ProductSku.IsValid(normalized))
        {
            throw new DomainRuleException(
                ProductsErrors.ProductSkuInvalid,
                $"The SKU '{normalized}' must be at most {ProductSku.MaxLength} characters of letters and digits joined by single '-', '_' or '.', optionally as two such parts joined by one ':'.");
        }

        Sku = normalized;
    }

    /// <summary>Sets or clears the metadata bag. The JSON is stored in compact form.</summary>
    /// <param name="metadata">
    /// A JSON object of at most <see cref="MaxMetadataBytes"/> bytes, or <see langword="null"/> or white
    /// space to clear the bag.
    /// </param>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductMetadataInvalid"/>: the text is larger than
    /// <see cref="MaxMetadataBytes"/> or is not a JSON object.
    /// </exception>
    public void SetMetadata(string? metadata)
    {
        if (string.IsNullOrWhiteSpace(metadata))
        {
            Metadata = null;
            return;
        }

        // Measured before parsing, so an oversized bag is refused without building its whole tree.
        if (!IsWithinMetadataSize(metadata))
        {
            throw new DomainRuleException(
                ProductsErrors.ProductMetadataInvalid,
                $"Product metadata must be at most {MaxMetadataBytes} bytes.");
        }

        var parsed = ParseMetadataObject(metadata)
            ?? throw new DomainRuleException(
                ProductsErrors.ProductMetadataInvalid,
                "Product metadata must be a JSON object.");
        Metadata = parsed.ToJsonString();
    }

    /// <summary>
    /// Replaces the image a virtual server of this product is created from and the images a client may rebuild it from. Ids are kept
    /// exactly as the platform wrote them (they are matched as they are), a blank one is dropped and one listed twice is kept once.
    /// </summary>
    /// <param name="imageId">The image to create the server from, or <see langword="null"/> or blank for none.</param>
    /// <param name="rebuildImageIds">The images a client may rebuild from; an empty list allows every image the platform lists.</param>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductDomainShapeInvalid"/>: an image is given to a <see cref="ProductType.Domain"/> product.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">An id is longer than <see cref="ImageIdMaxLength"/> or more than <see cref="MaxRebuildImages"/> are listed.</exception>
    public void SetImages(string? imageId, IEnumerable<string> rebuildImageIds)
    {
        ArgumentNullException.ThrowIfNull(rebuildImageIds);

        var image = string.IsNullOrWhiteSpace(imageId) ? null : imageId;
        var rebuild = rebuildImageIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();
        if (IsDomain && (image is not null || rebuild.Count > 0))
        {
            throw new DomainRuleException(
                ProductsErrors.ProductDomainShapeInvalid, "A domain product has no images: nothing is provisioned on it.");
        }

        if (image?.Length > ImageIdMaxLength || rebuild.Any(id => id.Length > ImageIdMaxLength) || rebuild.Count > MaxRebuildImages)
        {
            throw new ArgumentOutOfRangeException(nameof(rebuildImageIds), "An image id or the number of images is beyond what a product keeps.");
        }

        ImageId = image;
        _rebuildImageIds = rebuild;
    }

    /// <summary>Sets the certificate authority account a certificate product orders on.</summary>
    /// <param name="serverId">The server, or <see langword="null"/> for none.</param>
    /// <exception cref="ArgumentOutOfRangeException">The id is not positive.</exception>
    public void SetCertificateServer(int? serverId)
    {
        if (serverId is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(serverId), "A certificate server id must be positive.");
        }

        CertificateServerId = serverId;
    }

    /// <summary>Sets the vendor's licence product this product sells; the id is kept exactly as the plugin lists it.</summary>
    /// <param name="licenceProductId">The vendor product id, or <see langword="null"/> or blank for none.</param>
    /// <exception cref="ArgumentOutOfRangeException">The id is longer than <see cref="LicenceProductIdMaxLength"/>.</exception>
    public void SetLicenceProduct(string? licenceProductId)
    {
        var id = string.IsNullOrWhiteSpace(licenceProductId) ? null : licenceProductId.Trim();
        if (id?.Length > LicenceProductIdMaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(licenceProductId), "The licence product id is longer than a product keeps.");
        }

        LicenceProductId = id;
    }

    /// <summary>
    /// Replaces the locations a virtual server of this product may be created in. Ids are kept exactly as the platform wrote them, a
    /// blank one is dropped and one listed twice is kept once.
    /// </summary>
    /// <param name="locationIds">The allowed locations: empty for the platform's default, one to fix it, more to let the client choose.</param>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductDomainShapeInvalid"/>: a location is given to a <see cref="ProductType.Domain"/> product.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">An id is longer than <see cref="LocationIdMaxLength"/> or more than <see cref="MaxLocations"/> are listed.</exception>
    public void SetLocations(IEnumerable<string> locationIds)
    {
        ArgumentNullException.ThrowIfNull(locationIds);

        var locations = locationIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToList();
        if (IsDomain && locations.Count > 0)
        {
            throw new DomainRuleException(
                ProductsErrors.ProductDomainShapeInvalid, "A domain product has no locations: nothing is provisioned on it.");
        }

        if (locations.Any(id => id.Length > LocationIdMaxLength) || locations.Count > MaxLocations)
        {
            throw new ArgumentOutOfRangeException(nameof(locationIds), "A location id or the number of locations is beyond what a product keeps.");
        }

        _locationIds = locations;
    }

    /// <summary>
    /// Resolves the location a new virtual server of a product is created in from what the client asked for.
    /// </summary>
    /// <param name="allowed">The locations the product allows (<see cref="LocationIds"/>).</param>
    /// <param name="requested">The location the client chose, or <see langword="null"/> or blank for none.</param>
    /// <returns>
    /// The fixed location when the product allows one, the client's choice when it is one of the allowed set, and
    /// <see langword="null"/> when the product allows none (the platform's default).
    /// </returns>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductLocationInvalid"/>: the client must choose and did not, chose one outside the allowed set, or
    /// chose one for a product that does not let it.
    /// </exception>
    public static string? ResolveLocation(IReadOnlyList<string> allowed, string? requested)
    {
        ArgumentNullException.ThrowIfNull(allowed);

        var chosen = string.IsNullOrWhiteSpace(requested) ? null : requested;
        return allowed.Count switch
        {
            0 when chosen is null => null,
            1 when chosen is null || string.Equals(chosen, allowed[0], StringComparison.Ordinal) => allowed[0],
            > 1 when chosen is not null && allowed.Contains(chosen, StringComparer.Ordinal) => chosen,
            _ => throw new DomainRuleException(
                ProductsErrors.ProductLocationInvalid, "The location is not one the product allows."),
        };
    }

    /// <summary>Sets how many days a service stays usable after its due date before it is suspended.</summary>
    /// <param name="days">The grace period, from <see cref="MinGracePeriodDays"/> to <see cref="MaxGracePeriodDays"/>.</param>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductGracePeriodOutOfRange"/>: <paramref name="days"/> fails <see cref="IsValidGracePeriod"/>.
    /// </exception>
    public void SetGracePeriodDays(int days)
    {
        if (!IsValidGracePeriod(days))
        {
            throw new DomainRuleException(
                ProductsErrors.ProductGracePeriodOutOfRange,
                $"A grace period of {days} days is outside {MinGracePeriodDays} to {MaxGracePeriodDays}.");
        }

        GracePeriodDays = days;
    }

    /// <summary>Sets whether the product is an electronic service for VAT.</summary>
    /// <param name="isDigitalService">Whether the product is an electronic service.</param>
    public void SetDigitalService(bool isDigitalService) => IsDigitalService = isDigitalService;

    /// <summary>Replaces the free-trial settings of the product.</summary>
    /// <param name="trial">The new settings; the reminder days are kept descending.</param>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductTrialInvalid"/>: the settings fail <see cref="ProductTrial.IsValid"/>.
    /// <see cref="ProductsErrors.ProductDomainShapeInvalid"/>: the trial is switched on for a <see cref="ProductType.Domain"/> product.
    /// </exception>
    public void ConfigureTrial(ProductTrial trial)
    {
        ArgumentNullException.ThrowIfNull(trial);

        if (IsDomain && trial.Enabled)
        {
            throw new DomainRuleException(
                ProductsErrors.ProductDomainShapeInvalid,
                "A domain product cannot offer a trial: nothing is provisioned on it.");
        }

        if (IsOneTime && trial.Enabled)
        {
            throw new DomainRuleException(
                ProductsErrors.ProductOneTimeInvalid, "A product that is bought once cannot offer a trial.");
        }

        if (!ProductTrial.IsValid(trial.Days, trial.ReminderDays, trial.GracePeriodDays))
        {
            throw new DomainRuleException(
                ProductsErrors.ProductTrialInvalid,
                $"A trial of {trial.Days} days with reminders {ProductTrial.FormatReminderDays(trial.ReminderDays ?? [])} and a grace period of {trial.GracePeriodDays} days is not accepted.");
        }

        TrialEnabled = trial.Enabled;
        TrialDays = trial.Days;
        TrialAutoConvert = trial.AutoConvert;
        TrialReminderDays = ProductTrial.FormatReminderDays(trial.ReminderDays);
        TrialGracePeriodDays = trial.GracePeriodDays;
    }

    /// <summary>Sets how many services of this product may be live at once.</summary>
    /// <param name="max">The cap, at least one, or null for unlimited.</param>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductMaxActiveServicesInvalid"/>: <paramref name="max"/> is zero or negative.
    /// </exception>
    public void SetMaxActiveServices(int? max)
    {
        if (max is < 1)
        {
            throw new DomainRuleException(
                ProductsErrors.ProductMaxActiveServicesInvalid,
                $"A cap of {max} live services is not allowed; use null for unlimited or a number of at least 1.");
        }

        MaxActiveServices = max;
    }

    /// <summary>Sets whether a client may hold only one live service of this product.</summary>
    /// <param name="onePerClient"><see langword="true"/> to allow one live service per client.</param>
    public void SetOnePerClient(bool onePerClient) => OnePerClient = onePerClient;

    /// <summary>Makes the product a plugin's offer: owned by the plugin under its own key, and bought once.</summary>
    /// <param name="pluginId">The owning plugin's id.</param>
    /// <param name="offerKey">The plugin's name of the offer.</param>
    /// <exception cref="ArgumentException">The plugin id or the key is blank.</exception>
    /// <exception cref="DomainRuleException">
    /// Thrown with <see cref="ProductsErrors.ProductOneTimeInvalid"/> when the product is not a digital one, which alone can be
    /// sold once because nothing is provisioned for it.
    /// </exception>
    public void OfferAsPluginSale(string pluginId, string offerKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentException.ThrowIfNullOrWhiteSpace(offerKey);
        if (!IsDigital || TrialEnabled)
        {
            throw new DomainRuleException(
                ProductsErrors.ProductOneTimeInvalid, "Only a digital product without a trial can be sold once.");
        }

        OwnerPluginId = pluginId;
        OfferKey = offerKey;
        IsOneTime = true;
    }

    /// <summary>Removes a plugin's offer: the product is retired, never deleted.</summary>
    public void RemoveOffer()
    {
        IsOfferRemoved = true;
        Deactivate();
    }

    /// <summary>Offers a removed plugin offer again; whether it can be ordered is its status.</summary>
    public void RestoreOffer() => IsOfferRemoved = false;

    /// <summary>Replaces the choices handed to the provisioning panel's plugin with every create.</summary>
    /// <param name="options">The options.</param>
    public void SetPanelOptions(ProductPanelOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        PanelOptionsJson = options.Serialize();
    }

    /// <summary>Sets whether a client may reinstall a service of this product from the client area.</summary>
    /// <param name="clientMayReinstall"><see langword="true"/> to let the client reinstall.</param>
    public void SetClientMayReinstall(bool clientMayReinstall) => ClientMayReinstall = clientMayReinstall;

    /// <summary>Sets whether a client may cut the power of a virtual server of this product at once.</summary>
    /// <param name="allowClientForcePowerOff"><see langword="true"/> to let the client force the power off.</param>
    public void SetAllowClientForcePowerOff(bool allowClientForcePowerOff) => AllowClientForcePowerOff = allowClientForcePowerOff;

    /// <summary>Sets whether a service of this product is provisioned as a reseller account on the panel.</summary>
    /// <param name="provisionAsReseller"><see langword="true"/> to provision a reseller account.</param>
    public void SetProvisionAsReseller(bool provisionAsReseller) => ProvisionAsReseller = provisionAsReseller;

    /// <summary>
    /// Tells whether a product with these two rules takes a place that must be counted and locked: it has a cap on live
    /// services or is one-per-client. The one definition of the rule for the order paths; the product limits query
    /// states the same two columns in SQL, because a method cannot be translated.
    /// </summary>
    /// <param name="maxActiveServices">The product's cap on live services, or null when unlimited.</param>
    /// <param name="onePerClient">Whether a client may hold only one live service of the product.</param>
    /// <returns><see langword="true"/> when the product has a cap or is one-per-client.</returns>
    public static bool IsPlaceLimited(int? maxActiveServices, bool onePerClient) => maxActiveServices is not null || onePerClient;

    /// <summary>Marks the product inactive so it cannot be ordered.</summary>
    public void Deactivate() => Status = ProductStatus.Inactive;

    /// <summary>Marks the product active so it can be ordered again.</summary>
    public void Activate() => Status = ProductStatus.Active;

    /// <summary>Sets (or replaces) the price for a currency and cycle.</summary>
    /// <param name="currencyCode">ISO 4217 alpha code, any case.</param>
    /// <param name="cycle">The billing cycle.</param>
    /// <param name="amount">The amount; must not be negative.</param>
    /// <exception cref="ArgumentOutOfRangeException">The amount is negative.</exception>
    public void SetPrice(string currencyCode, BillingCycle cycle, decimal amount)
    {
        ArgumentNullException.ThrowIfNull(currencyCode);
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "A price cannot be negative.");
        }

        var code = currencyCode.ToUpperInvariant();
        var existing = _prices.FirstOrDefault(p => p.CurrencyCode == code && p.Cycle == cycle);
        if (existing is null)
        {
            _prices.Add(new ProductPrice(code, cycle, amount));
        }
        else
        {
            existing.SetAmount(amount);
        }
    }

    /// <summary>Removes every price in a currency, so the product no longer sells in it.</summary>
    /// <param name="currencyCode">ISO 4217 alpha code, any case.</param>
    public void RemovePrices(string currencyCode)
    {
        var code = currencyCode.ToUpperInvariant();
        _prices.RemoveAll(p => p.CurrencyCode == code);
    }

    /// <summary>
    /// Makes the stored prices match <paramref name="prices"/>. Every currency listed is rewritten
    /// in full: a cycle left null is removed, not kept at its old amount.
    /// </summary>
    /// <param name="prices">The prices to store, one entry per currency.</param>
    /// <param name="replaceAllCurrencies">
    /// <see langword="true"/> when a currency absent from <paramref name="prices"/> is removed, so
    /// the list is the whole truth; <see langword="false"/> when only the listed currencies change,
    /// because the caller spoke for those alone.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">An amount is negative.</exception>
    public void ReplacePrices(IReadOnlyCollection<ProductCurrencyPrices> prices, bool replaceAllCurrencies)
    {
        ArgumentNullException.ThrowIfNull(prices);

        if (replaceAllCurrencies)
        {
            var wanted = prices.Select(p => p.CurrencyCode.ToUpperInvariant()).ToHashSet();
            _prices.RemoveAll(p => !wanted.Contains(p.CurrencyCode));
        }

        foreach (var entry in prices)
        {
            RemovePrices(entry.CurrencyCode);
            foreach (var (cycle, amount) in entry.Priced())
            {
                SetPrice(entry.CurrencyCode, cycle, amount);
            }
        }
    }

    /// <summary>Reads the stored price for a currency and cycle.</summary>
    /// <param name="currencyCode">ISO 4217 alpha code, any case.</param>
    /// <param name="cycle">The billing cycle.</param>
    /// <returns>The amount, or <see langword="null"/> when the product has no price for that pair.</returns>
    public decimal? PriceFor(string currencyCode, BillingCycle cycle)
    {
        var code = currencyCode.ToUpperInvariant();
        return _prices.FirstOrDefault(p => p.CurrencyCode == code && p.Cycle == cycle)?.Amount;
    }

    /// <summary>
    /// The lowest price per month the product is sold at in a currency, taken across every cycle it
    /// has a stored price for: each price is divided by the months its cycle covers
    /// (<see cref="Billing.RenewalPeriod.MonthsIn"/>), so a product priced only quarterly,
    /// semi-annually or biennially still has a "from" price.
    /// </summary>
    /// <param name="currencyCode">ISO 4217 alpha code, any case.</param>
    /// <returns>
    /// The smallest monthly equivalent, rounded to two decimals, or <see langword="null"/> when the
    /// product has no price in that currency.
    /// </returns>
    public decimal? LowestMonthlyPrice(string currencyCode)
    {
        var code = currencyCode.ToUpperInvariant();
        var perMonth = _prices
            .Where(p => p.CurrencyCode == code)
            .Select(p => p.Amount / Billing.RenewalPeriod.MonthsIn(p.Cycle))
            .ToList();

        return perMonth.Count == 0 ? null : Math.Round(perMonth.Min(), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Whether the product has at least one price in a currency.</summary>
    /// <param name="currencyCode">ISO 4217 alpha code, any case.</param>
    /// <returns><see langword="true"/> when a client billed in that currency can buy it.</returns>
    public bool SellsIn(string currencyCode)
    {
        var code = currencyCode.ToUpperInvariant();
        return _prices.Any(p => p.CurrencyCode == code);
    }

    /// <summary>
    /// Refuses a hosting package or a server group on a <see cref="ProductType.Domain"/> product, the one
    /// place that rule is written: a domain product is only what a domain order line hangs off, nothing is
    /// provisioned on it and the extension price list prices the domain itself.
    /// </summary>
    /// <param name="type">The product's type; any type but <see cref="ProductType.Domain"/> is not checked.</param>
    /// <param name="packageName">The hosting package name, which a domain product has none of.</param>
    /// <param name="serverGroupId">The server group, which a domain product has none of.</param>
    /// <exception cref="DomainRuleException">
    /// <see cref="ProductsErrors.ProductDomainShapeInvalid"/>: the type is <see cref="ProductType.Domain"/> and a
    /// package or a server group is given.
    /// </exception>
    private static void EnsureDomainShape(ProductType type, string? packageName, int? serverGroupId)
    {
        if (type == ProductType.Domain && (!string.IsNullOrWhiteSpace(packageName) || serverGroupId is not null))
        {
            throw new DomainRuleException(
                ProductsErrors.ProductDomainShapeInvalid,
                "A domain product has no package or server group: nothing is provisioned on it.");
        }
    }

    /// <summary>Parses metadata text and keeps it only when its root is a JSON object.</summary>
    /// <param name="metadata">The candidate metadata text.</param>
    /// <returns>The parsed object, or <see langword="null"/> when the text is empty, not JSON, or not an object.</returns>
    private static JsonObject? ParseMetadataObject(string? metadata)
    {
        if (string.IsNullOrWhiteSpace(metadata))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(metadata) as JsonObject;
        }
        catch (JsonException)
        {
            // Malformed JSON is a refusal the caller decides on, not a crash.
            return null;
        }
    }
}
