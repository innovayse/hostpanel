using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Application.Products.Common;

/// <summary>A product's display name, its monthly and annual prices in the caller's billing currency and what a billed line keeps of it.</summary>
/// <param name="Id">The product the summary describes.</param>
/// <param name="Name">The product's display name.</param>
/// <param name="MonthlyPrice">The monthly price in the caller's currency; null when the product is not sold monthly in it.</param>
/// <param name="AnnualPrice">The annual price in the caller's currency; null when the product is not sold annually in it.</param>
/// <param name="FromPrice">The lowest monthly equivalent across every cycle priced in the caller's currency; null when the product has no price in it.</param>
/// <param name="Sku">The product's SKU; null when it has none.</param>
/// <param name="Fulfilment">What an invoice line charging for the product keeps a copy of.</param>
/// <param name="ClientMayReinstall">Whether a client may reinstall a service of the product from the client area.</param>
/// <param name="Type">The product's type, which says what a service of it is (an SSL certificate, a hosting account, ...).</param>
/// <param name="IsPluginOffer">Whether the product is a plugin's offer, whose services are no hosting.</param>
public sealed record ProductSummaryDto(
    int Id, string Name, decimal? MonthlyPrice, decimal? AnnualPrice, decimal? FromPrice, string? Sku, ProductFulfilmentDto Fulfilment,
    bool ClientMayReinstall = false, ProductType Type = ProductType.Other, bool IsPluginOffer = false);
