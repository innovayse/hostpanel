using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Application.Products.Common;

/// <summary>
/// What an order needs to know about a product it is about to sell: its name, whether it is on
/// sale, its stored prices in the currency the order bills in and what the invoice line keeps of it.
/// </summary>
/// <param name="Id">The product id.</param>
/// <param name="Name">The product's display name, snapshotted onto the order line.</param>
/// <param name="Status">The product's status; only an active product may be ordered.</param>
/// <param name="Type">The product type, which decides what the order line must carry (a licence line its binding).</param>
/// <param name="Price">The product's stored prices in the requested currency; a null cycle is not sold in it.</param>
/// <param name="Fulfilment">What the invoice line charging for the product keeps a copy of.</param>
/// <param name="MaxActiveServices">How many services of the product may be live at once, or null when unlimited.</param>
/// <param name="OnePerClient">Whether a client may hold only one live service of the product.</param>
public sealed record OrderableProductDto(
    int Id,
    string Name,
    ProductStatus Status,
    ProductType Type,
    ProductPriceDto Price,
    ProductFulfilmentDto Fulfilment,
    int? MaxActiveServices = null,
    bool OnePerClient = false);
