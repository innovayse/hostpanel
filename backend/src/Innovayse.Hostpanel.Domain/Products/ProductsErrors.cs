namespace Innovayse.Hostpanel.Domain.Products;

/// <summary>
/// Refusal codes the <see cref="Product"/> aggregate throws as
/// <see cref="Innovayse.Hostpanel.Domain.DomainRuleException"/>.
/// </summary>
/// <remarks>
/// Declared here, not in <c>Application.Common.Errors.HostpanelErrorCodes</c>, because Domain may
/// not reference Application; <c>HostpanelErrorCodes</c> re-declares the same string values from
/// these constants so <c>ResourceCoverageTests</c> (which only reflects over
/// <c>HostpanelErrorCodes</c>) still requires a sentence for each one in every language.
/// SKU uniqueness is not here: it spans products, so the handler checks it and answers with
/// <c>PRODUCT_SKU_ALREADY_IN_USE</c>.
/// </remarks>
public static class ProductsErrors
{
    /// <summary>
    /// The SKU does not match <see cref="ProductSku.Pattern"/> or is longer than
    /// <see cref="ProductSku.MaxLength"/> after normalisation (400): <see cref="Product.SetSku"/>.
    /// </summary>
    public const string ProductSkuInvalid = "PRODUCT_SKU_INVALID";

    /// <summary>
    /// The metadata is not a JSON object or is larger than <see cref="Product.MaxMetadataBytes"/> (400):
    /// <see cref="Product.SetMetadata"/>.
    /// </summary>
    public const string ProductMetadataInvalid = "PRODUCT_METADATA_INVALID";

    /// <summary>A panel option key or value is outside the rules, or there are too many (400): <see cref="ProductPanelOptions.From"/>.</summary>
    public const string ProductPanelOptionsInvalid = "PRODUCT_PANEL_OPTIONS_INVALID";

    /// <summary>
    /// The grace period is outside <see cref="Product.MinGracePeriodDays"/> to
    /// <see cref="Product.MaxGracePeriodDays"/> days (400): <see cref="Product.SetGracePeriodDays"/>.
    /// </summary>
    public const string ProductGracePeriodOutOfRange = "PRODUCT_GRACE_PERIOD_OUT_OF_RANGE";

    /// <summary>
    /// The free-trial settings are outside what is accepted (400): a length outside
    /// <see cref="ProductTrial.MinDays"/> to <see cref="ProductTrial.MaxDays"/> days, a grace period outside
    /// <see cref="ProductTrial.MinGracePeriodDays"/> to <see cref="ProductTrial.MaxGracePeriodDays"/> days, or
    /// reminder days that repeat, number more than <see cref="ProductTrial.MaxReminders"/> or do not fall
    /// before the end of the trial: <see cref="Product.ConfigureTrial"/>.
    /// </summary>
    public const string ProductTrialInvalid = "PRODUCT_TRIAL_INVALID";

    /// <summary>
    /// A <see cref="Enums.ProductType.Domain"/> product is given a hosting package, a server group, a
    /// trial or a virtual server image (400): <see cref="Product.Create"/>, <see cref="Product.Update"/>,
    /// <see cref="Product.ConfigureTrial"/> and <see cref="Product.SetImages"/>. Nothing is provisioned on a domain product.
    /// </summary>
    public const string ProductDomainShapeInvalid = "PRODUCT_DOMAIN_SHAPE_INVALID";

    /// <summary>A product that is bought once is not a digital product, or is given a trial.</summary>
    public const string ProductOneTimeInvalid = "PRODUCT_ONE_TIME_INVALID";

    /// <summary>
    /// The location asked for a new virtual server is not one the product allows (400): <see cref="Product.ResolveLocation"/>. The
    /// client must choose one of the allowed set when the product allows more than one, and may not choose when it allows fewer.
    /// </summary>
    public const string ProductLocationInvalid = "PRODUCT_LOCATION_INVALID";

    /// <summary>
    /// The product's platform creates a server only with an SSH public key, and the order carries none (400). Raised by the
    /// order checks, never by the aggregates, which only keep a key they were given.
    /// </summary>
    public const string ProductSshKeyRequired = "PRODUCT_SSH_KEY_REQUIRED";

    /// <summary>The SSH public key of an order is not a valid public key, or is a private key (400).</summary>
    public const string ProductSshKeyInvalid = "PRODUCT_SSH_KEY_INVALID";

    /// <summary>
    /// The product asks for reseller accounts, and the panel behind its server group has no plugin that supports them (400). Raised by the
    /// product commands, and by the panel call when a plugin that was swapped out since no longer declares the capability.
    /// </summary>
    public const string ProductResellerNotSupported = "PRODUCT_RESELLER_NOT_SUPPORTED";

    /// <summary>
    /// The cap on live services is negative (400): <see cref="Product.SetMaxActiveServices"/>. Zero is the unlimited
    /// cap on the command and never reaches the aggregate.
    /// </summary>
    public const string ProductMaxActiveServicesInvalid = "PRODUCT_MAX_ACTIVE_SERVICES_INVALID";

    /// <summary>
    /// A bundle with a domain names no 1 to 10 year period, or one without a domain names a period (400):
    /// <see cref="ProductBundle.Update"/>.
    /// </summary>
    public const string ProductBundleDomainTermInvalid = "PRODUCT_BUNDLE_DOMAIN_TERM_INVALID";

    /// <summary>
    /// The discount type, amount and currency do not agree: a percentage is from 0 to 100, a fixed amount
    /// is not negative and carries a currency, no discount carries neither (400): <see cref="ProductBundle.Update"/>.
    /// </summary>
    public const string ProductBundleDiscountInvalid = "PRODUCT_BUNDLE_DISCOUNT_INVALID";

    /// <summary>The bundle has no product in it (400): <see cref="ProductBundle.Update"/>.</summary>
    public const string ProductBundleItemsRequired = "PRODUCT_BUNDLE_ITEMS_REQUIRED";

    /// <summary>The same product is listed in the bundle more than once (400): <see cref="ProductBundle.Update"/>.</summary>
    public const string ProductBundleItemDuplicate = "PRODUCT_BUNDLE_ITEM_DUPLICATE";

    /// <summary>The bundle does not have exactly one primary product (400): <see cref="ProductBundle.Update"/>.</summary>
    public const string ProductBundlePrimaryInvalid = "PRODUCT_BUNDLE_PRIMARY_INVALID";

    /// <summary>
    /// The quantity range does not fit the group: a quantity group needs a minimum from zero and a maximum
    /// of at least one and not below it, and every other type must carry none (400):
    /// <see cref="ProductOptionGroup.Create"/> and <see cref="ProductOptionGroup.Update"/>.
    /// </summary>
    public const string ProductOptionQuantityRangeInvalid = "PRODUCT_OPTION_QUANTITY_RANGE_INVALID";

    /// <summary>
    /// The group's type holds one option and already has it (400): <see cref="ProductOptionGroup.AddOption"/>.
    /// </summary>
    public const string ProductOptionCountNotAllowed = "PRODUCT_OPTION_COUNT_NOT_ALLOWED";

    /// <summary>
    /// The last option of a required group cannot be removed, since a group without options is not offered
    /// and would silently stop being required (400): <see cref="ProductOptionGroup.RemoveOption"/>.
    /// </summary>
    public const string ProductOptionRequiredNeedsOption = "PRODUCT_OPTION_REQUIRED_NEEDS_OPTION";

    /// <summary>
    /// A text option was given a price, which a free text value cannot carry (400):
    /// <see cref="ProductOptionGroup.AddOption"/> and <see cref="ProductOptionGroup.UpdateOption"/>.
    /// </summary>
    public const string ProductOptionPriceNotAllowed = "PRODUCT_OPTION_PRICE_NOT_ALLOWED";

    /// <summary>
    /// An option modifier is negative, or a percentage above 100 (400):
    /// <see cref="ProductOptionGroup.AddOption"/> and <see cref="ProductOptionGroup.UpdateOption"/>.
    /// </summary>
    public const string ProductOptionPriceOutOfRange = "PRODUCT_OPTION_PRICE_OUT_OF_RANGE";

    /// <summary>
    /// The id names no option of the group (404): <see cref="ProductOptionGroup.UpdateOption"/> and
    /// <see cref="ProductOptionGroup.RemoveOption"/>.
    /// </summary>
    public const string ProductOptionNotFound = "PRODUCT_OPTION_NOT_FOUND";

    /// <summary>
    /// The options chosen for an ordered product do not fit what the product offers: a group it does not have, a group
    /// answered twice, a required group left unanswered, a choice the group does not hold, or an amount or text outside
    /// the group's limits (400): <see cref="ProductOptionSelection.Resolve"/>.
    /// </summary>
    public const string ProductOptionAnswerInvalid = "PRODUCT_OPTION_ANSWER_INVALID";
}
