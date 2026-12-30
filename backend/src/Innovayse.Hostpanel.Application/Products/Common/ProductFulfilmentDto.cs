using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Application.Products.Common;

/// <summary>
/// The facts about a product that a billed line must keep a copy of, as the Products module answers them
/// to the modules that bill it.
/// </summary>
/// <param name="ProductId">The product's id.</param>
/// <param name="IsDigital">Whether the product is a digital one, delivered by fulfilment plugins instead of provisioned on a hosting account.</param>
/// <param name="Sku">The product's normalised SKU, or <see langword="null"/> when it has none.</param>
/// <param name="Metadata">The product's metadata, the JSON object text as the product holds it, or <see langword="null"/> when it has none.</param>
/// <param name="GracePeriodDays">How many days past the due date the product stays usable.</param>
/// <param name="IsDigitalService">Whether the product is an electronic service for VAT.</param>
/// <param name="IsOneTime">Whether the product is bought once and never renewed.</param>
/// <param name="OwnerPluginId">The plugin whose offer the product is, or <see langword="null"/> for any other product.</param>
public sealed record ProductFulfilmentDto(int ProductId, bool IsDigital, string? Sku, string? Metadata, int GracePeriodDays, bool IsDigitalService, bool IsOneTime = false, string? OwnerPluginId = null)
{
    /// <summary>Copies these facts into the snapshot a billed line carries.</summary>
    /// <param name="billingCycle">The billing cycle the product is sold on in that line.</param>
    /// <returns>The snapshot for the invoice line.</returns>
    public ProductSnapshot ToSnapshot(BillingCycle billingCycle) =>
        new(ProductId, billingCycle, IsDigital, Sku, Metadata, GracePeriodDays, IsDigitalService, IsOneTime);
}
