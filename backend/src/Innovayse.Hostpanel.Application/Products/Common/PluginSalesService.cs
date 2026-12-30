using System.Text.RegularExpressions;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Billing.Currencies.Common;
using Innovayse.Hostpanel.Application.Billing.Currencies.Queries.ConvertAmounts;
using Innovayse.Hostpanel.Application.Billing.Currencies.Queries.ListCurrencies;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Clients.Queries.GetClient;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Plugins.Common;
using Innovayse.Hostpanel.Application.Products.Commands.CreateProduct;
using Innovayse.Hostpanel.Application.Products.Commands.CreateProductGroup;
using Innovayse.Hostpanel.Application.Products.Commands.RemovePluginOffer;
using Innovayse.Hostpanel.Application.Products.Commands.UpdateProduct;
using Innovayse.Hostpanel.Application.Products.Extensions;
using Innovayse.Hostpanel.Application.Products.Queries.CheckProductLimits;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

/*
 * The sales half of the plugin host API (IPluginHostSalesApi), an Application service for the same reason the hosting and
 * billing document ones are: the host API is an Infrastructure adapter that holds no data context.
 *
 * The order of the checks is fixed: the manifest declares hostAccess "sales" and the area allows the action before anything
 * is read; the specification is checked before anything is written; and every read and write is filtered by the plugin id
 * of the call's binding, never by the SKU, so a plugin can neither see nor change a product it does not own, whatever SKU
 * it carries. Products are created and changed through the catalogue's own commands.
 */

namespace Innovayse.Hostpanel.Application.Products.Common;

/// <summary>Lists, saves and removes the offers a plugin sells through the checkout.</summary>
public sealed partial class PluginSalesService
{
    /// <summary>The longest name a product group holds.</summary>
    private const int GroupNameMaxLength = 100;

    /// <summary>The database, read only here; writes go through the catalogue's commands.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Dispatches the catalogue commands and the queries of other modules.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Reads the calling plugin's manifest.</summary>
    private readonly IPluginEndpointResolver _plugins;

    /// <summary>Resolves the base currency and the one a client pays in.</summary>
    private readonly IPayerCurrencyResolver _payerCurrency;

    /// <summary>Initializes a new instance of the <see cref="PluginSalesService"/> class.</summary>
    /// <param name="context">The database.</param>
    /// <param name="bus">Dispatches commands and queries.</param>
    /// <param name="plugins">Reads plugin manifests.</param>
    /// <param name="payerCurrency">Resolves currencies.</param>
    public PluginSalesService(
        IHostpanelDbContext context, IMessageBus bus, IPluginEndpointResolver plugins, IPayerCurrencyResolver payerCurrency)
    {
        _context = context;
        _bus = bus;
        _plugins = plugins;
        _payerCurrency = payerCurrency;
    }

    /// <summary>Lists the plugin's offers: all of them for an admin call, what the client can buy for a client call.</summary>
    /// <param name="binding">The call's plugin, area, client and permissions.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The offers ordered by price and key, or <c>NotAllowed</c> without the <c>sales</c> host access.</returns>
    public async Task<PluginHostOutcome<IReadOnlyList<PluginOffer>>> ListAsync(PluginCallBinding binding, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(binding);

        if (DeclaringName(binding) is null)
        {
            return PluginHostOutcome<IReadOnlyList<PluginOffer>>.Refused(PluginHostAccessFailure.NotAllowed);
        }

        // A plugin that is told of no payment sells nothing, so a client is offered nothing of it.
        var offers = binding.Area == PluginArea.Admin
            ? await ListAllAsync(binding.PluginId, ct)
            : Fulfils(binding.PluginId) ? await ListBuyableAsync(binding, ct) : [];

        return PluginHostOutcome<IReadOnlyList<PluginOffer>>.Granted(
            offers.OrderBy(o => o.Price).ThenBy(o => o.Key, StringComparer.Ordinal).ToList());
    }

    /// <summary>Creates or updates one offer of the plugin, on an admin call.</summary>
    /// <param name="binding">The call's plugin and area.</param>
    /// <param name="spec">What to sell and for how much.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The saved offer priced in the base currency, or why it was refused.</returns>
    public async Task<PluginHostOutcome<PluginOffer>> SaveAsync(PluginCallBinding binding, PluginOfferSpec spec, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(spec);

        var pluginName = DeclaringName(binding);
        if (pluginName is null || binding.Area != PluginArea.Admin || !Fulfils(binding.PluginId))
        {
            return Refused(PluginHostAccessFailure.NotAllowed);
        }

        var baseCurrency = await _payerCurrency.BaseAsync(ct);
        var sku = $"{binding.PluginId}:{spec.Key}";
        if (!IsAcceptable(spec, sku, baseCurrency.Decimals))
        {
            return Refused(PluginHostAccessFailure.InvalidRequest);
        }

        var existing = await FindOwnedAsync(binding.PluginId, spec.Key, ct);

        // Asked before anything is written, so a refused save leaves no empty group behind.
        if (await _context.ProductSkuInUseAsync(sku, existing?.Id, ct))
        {
            return Refused(PluginHostAccessFailure.Conflict);
        }

        if ((existing is null || existing.IsOfferRemoved)
            && await _context.Products.CountAsync(p => p.OwnerPluginId == binding.PluginId && !p.IsOfferRemoved, ct)
                >= IPluginHostSalesApi.MaxOffers)
        {
            return Refused(PluginHostAccessFailure.LimitReached);
        }

        var prices = await PricesAsync(spec.Price, baseCurrency.Code, ct);
        if (prices is null)
        {
            return Refused(PluginHostAccessFailure.Unavailable);
        }

        var name = spec.Name.Trim();
        var description = string.IsNullOrWhiteSpace(spec.Description) ? null : spec.Description.Trim();

        int productId;
        if (existing is null)
        {
            var created = await CreateAsync(binding.PluginId, pluginName, name, description, sku, prices, spec, ct);
            if (created.IsFailure)
            {
                return Refused(FailureOf(created.ErrorCode));
            }

            productId = created.Value;
        }
        else
        {
            // Website, slug, package and group are staff's to set, so they are sent back as stored. An empty metadata
            // string clears the stored bag, where null would keep it.
            var updated = await _bus.InvokeAsync<Result>(
                new UpdateProductCommand(
                    existing.Id, name, description, existing.Website, existing.Slug, existing.PackageName, prices,
                    existing.ServerGroupId, Sku: sku, Metadata: spec.Metadata ?? string.Empty, IsHidden: !spec.Active)
                {
                    RestoresOffer = true,
                },
                ct);
            if (updated.IsFailure)
            {
                return Refused(FailureOf(updated.ErrorCode));
            }

            productId = existing.Id;
        }

        // Read back, so a save and a list answer the same text: the database rewrites a stored JSON object.
        var metadata = await _context.Products.AsNoTracking().Where(p => p.Id == productId).Select(p => p.Metadata).SingleAsync(ct);

        return PluginHostOutcome<PluginOffer>.Granted(
            ToOffer(spec.Key, productId, name, description, spec.Price, baseCurrency.Code, spec.Active, metadata));
    }

    /// <summary>Stops selling one offer of the plugin, on an admin call.</summary>
    /// <param name="binding">The call's plugin and area.</param>
    /// <param name="key">The offer's key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="null"/> when the offer is retired, or why it was refused.</returns>
    public async Task<PluginHostAccessFailure?> RemoveAsync(PluginCallBinding binding, string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(key);

        if (DeclaringName(binding) is null || binding.Area != PluginArea.Admin)
        {
            return PluginHostAccessFailure.NotAllowed;
        }

        var existing = await FindOwnedAsync(binding.PluginId, key, ct);
        if (existing is null)
        {
            return PluginHostAccessFailure.NotFound;
        }

        var removed = await _bus.InvokeAsync<Result>(new RemovePluginOfferCommand(existing.Id), ct);
        return removed.IsFailure ? FailureOf(removed.ErrorCode) : null;
    }

    /// <summary>The shape of an offer key: lower-case segments joined by one separator, so it reads back from the SKU unchanged.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9]+(?:[-_.][a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();

    /// <summary>Checks a specification against the limits of the API and of the catalogue.</summary>
    /// <param name="spec">The specification; its members come from plugin code and may be null despite their types.</param>
    /// <param name="sku">The SKU the offer would take.</param>
    /// <param name="decimals">The decimals of the base currency.</param>
    /// <returns><see langword="true"/> when the offer can be stored as it is.</returns>
    private static bool IsAcceptable(PluginOfferSpec spec, string sku, int decimals)
    {
        return spec.Key is { Length: <= IPluginHostSalesApi.MaxKeyLength }
            && KeyPattern().IsMatch(spec.Key)
            && ProductSku.IsValid(sku)
            && !string.IsNullOrWhiteSpace(spec.Name)
            && spec.Name.Trim().Length <= IPluginHostSalesApi.MaxNameLength
            && (spec.Description?.Trim().Length ?? 0) <= IPluginHostSalesApi.MaxDescriptionLength
            && spec.Price > 0m
            && spec.Price <= IPluginHostSalesApi.MaxPrice
            && Math.Round(spec.Price, decimals) == spec.Price
            && (string.IsNullOrWhiteSpace(spec.Metadata)
                || (Product.IsWithinMetadataSize(spec.Metadata) && Product.IsValidMetadata(spec.Metadata)));
    }

    /// <summary>Turns a catalogue command's refusal into the API's.</summary>
    /// <param name="errorCode">The command's error code.</param>
    /// <returns>The failure the plugin is told.</returns>
    private static PluginHostAccessFailure FailureOf(string? errorCode)
    {
        return errorCode switch
        {
            HostpanelErrorCodes.PRODUCT_SKU_ALREADY_IN_USE => PluginHostAccessFailure.Conflict,
            HostpanelErrorCodes.INSTANCE_PRODUCT_LIMIT_REACHED => PluginHostAccessFailure.LimitReached,
            HostpanelErrorCodes.PRODUCT_NOT_FOUND => PluginHostAccessFailure.NotFound,
            _ => PluginHostAccessFailure.Unavailable,
        };
    }

    /// <summary>Builds the answer for one offer.</summary>
    /// <param name="key">The offer's key.</param>
    /// <param name="productId">The product.</param>
    /// <param name="name">The name.</param>
    /// <param name="description">The description.</param>
    /// <param name="price">The price.</param>
    /// <param name="currency">The currency of the price.</param>
    /// <param name="active">Whether it can be bought.</param>
    /// <param name="metadata">The offer's stored metadata.</param>
    /// <returns>The offer with its checkout path in the client portal.</returns>
    private static PluginOffer ToOffer(
        string key, int productId, string name, string? description, decimal price, string currency, bool active, string? metadata)
    {
        return new PluginOffer(key, productId, name, description, price, currency, active, $"/configure/{productId}", metadata);
    }

    /// <summary>Shorthand for a refused save.</summary>
    /// <param name="failure">Why.</param>
    /// <returns>The refusal.</returns>
    private static PluginHostOutcome<PluginOffer> Refused(PluginHostAccessFailure failure)
    {
        return PluginHostOutcome<PluginOffer>.Refused(failure);
    }

    /// <summary>Reads the plugin's name when its manifest declares the <c>sales</c> host access.</summary>
    /// <param name="binding">The call.</param>
    /// <returns>The manifest's name, or <see langword="null"/> when the plugin may not use the API.</returns>
    private string? DeclaringName(PluginCallBinding binding)
    {
        var manifest = _plugins.Find(binding.PluginId);
        return manifest is not null && manifest.HostAccess.Contains(PluginHostAccess.Sales, StringComparer.Ordinal)
            ? manifest.Name
            : null;
    }

    /// <summary>Whether the plugin is told about invoices, by its type or by the capability.</summary>
    /// <param name="pluginId">The calling plugin.</param>
    /// <returns><see langword="true"/> when a paid offer of it can be delivered.</returns>
    private bool Fulfils(string pluginId) =>
        _plugins.Find(pluginId) is { } manifest
        && (manifest.Type == PluginType.Fulfilment
            || manifest.Capabilities.Contains(PluginCapabilities.Fulfilment, StringComparer.Ordinal));

    /// <summary>Reads the product of one of the plugin's offers, removed ones included.</summary>
    /// <param name="pluginId">The owning plugin.</param>
    /// <param name="key">The offer's key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The product, or <see langword="null"/> when the plugin never saved the key.</returns>
    private Task<Product?> FindOwnedAsync(string pluginId, string key, CancellationToken ct)
    {
        return _context.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.OwnerPluginId == pluginId && p.OfferKey == key, ct);
    }

    /// <summary>The product group created for the plugin's offers.</summary>
    /// <param name="pluginId">The plugin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The group's id, or <see langword="null"/> before the plugin's first save.</returns>
    private Task<int?> OwnedGroupAsync(string pluginId, CancellationToken ct) =>
        _context.ProductGroups.Where(g => g.OwnerPluginId == pluginId).Select(g => (int?)g.Id).SingleOrDefaultAsync(ct);

    /// <summary>Reads the plugin's offers that were not removed, with their prices.</summary>
    /// <param name="pluginId">The owning plugin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The products.</returns>
    private Task<List<Product>> OwnedAsync(string pluginId, CancellationToken ct)
    {
        return _context.Products
            .AsNoTracking()
            .Include(p => p.Prices)
            .Where(p => p.OwnerPluginId == pluginId && !p.IsOfferRemoved)
            .ToListAsync(ct);
    }

    /// <summary>Lists every offer as an administrator sees it, priced in the base currency.</summary>
    /// <param name="pluginId">The owning plugin.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The offers.</returns>
    private async Task<IReadOnlyList<PluginOffer>> ListAllAsync(string pluginId, CancellationToken ct)
    {
        var currency = (await _payerCurrency.BaseAsync(ct)).Code;
        var products = await OwnedAsync(pluginId, ct);
        return products
            .Select(p => ToOffer(
                p.OfferKey!, p.Id, p.Name, p.Description, p.PriceFor(currency, BillingCycle.Monthly) ?? 0m, currency,
                p.Status == ProductStatus.Active, p.Metadata))
            .ToList();
    }

    /// <summary>Lists what the call's client can buy now, by the rules the catalogue and checkout apply.</summary>
    /// <param name="binding">The client call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The offers in the client's currency; empty when the caller may not order.</returns>
    private async Task<IReadOnlyList<PluginOffer>> ListBuyableAsync(PluginCallBinding binding, CancellationToken ct)
    {
        if (binding.ClientId is not { } clientId || !binding.Permissions.HasFlag(ClientPermission.PlaceNewOrders))
        {
            return [];
        }

        var client = await _bus.InvokeAsync<Result<ClientDto>>(new GetClientQuery(clientId), ct);
        if (client.IsFailure || client.Value!.Status.EnsureMayTransact().IsFailure)
        {
            return [];
        }

        var currency = (await _payerCurrency.ForClientAsync(clientId, ct)).Code;
        var products = (await OwnedAsync(binding.PluginId, ct)).Where(p => p.Status == ProductStatus.Active).ToList();
        var groupIds = products.Select(p => p.GroupId).Distinct().ToList();
        var activeGroups = await _context.ProductGroups
            .AsNoTracking()
            .Where(g => groupIds.Contains(g.Id) && g.IsActive)
            .Select(g => g.Id)
            .ToListAsync(ct);

        var offers = new List<PluginOffer>();
        foreach (var product in products.Where(p => activeGroups.Contains(p.GroupId)))
        {
            if (product.PriceFor(currency, BillingCycle.Monthly) is not { } price)
            {
                continue;
            }

            // Staff may cap an offer like any product; one the client has no place left in is not buyable.
            if (Product.IsPlaceLimited(product.MaxActiveServices, product.OnePerClient)
                && (await _bus.InvokeAsync<Result>(new CheckProductLimitsQuery([product.Id], clientId), ct)).IsFailure)
            {
                continue;
            }

            offers.Add(ToOffer(
                product.OfferKey!, product.Id, product.Name, product.Description, price, currency, true, product.Metadata));
        }

        return offers;
    }

    /// <summary>Prices an offer in the base currency and every other enabled one, converted at today's rates.</summary>
    /// <param name="price">The price in the base currency.</param>
    /// <param name="baseCurrency">The base currency's code.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The monthly price of each currency, or <see langword="null"/> when the currencies cannot be read.</returns>
    private async Task<IReadOnlyList<ProductPriceDto>?> PricesAsync(decimal price, string baseCurrency, CancellationToken ct)
    {
        var listed = await _bus.InvokeAsync<Result<IReadOnlyList<CurrencyDto>>>(new ListCurrenciesQuery(EnabledOnly: true), ct);
        if (listed.IsFailure)
        {
            return null;
        }

        var prices = new List<ProductPriceDto> { MonthlyOnly(baseCurrency, price) };
        foreach (var currency in listed.Value!.Where(c => c.Code != baseCurrency))
        {
            var converted = await _bus.InvokeAsync<Result<ConvertedAmountsDto>>(
                new ConvertAmountsQuery(currency.Code, [new CurrencyAmountDto(price, baseCurrency)]), ct);
            if (converted.IsFailure)
            {
                return null;
            }

            prices.Add(MonthlyOnly(currency.Code, converted.Value!.Amounts[0].Amount));
        }

        return prices;
    }

    /// <summary>A price entry with the monthly figure only, which is where a product sold once keeps its price.</summary>
    /// <param name="currency">The currency.</param>
    /// <param name="price">The price.</param>
    /// <returns>The entry.</returns>
    private static ProductPriceDto MonthlyOnly(string currency, decimal price)
    {
        return ProductPriceDto.Of(currency, cycle => cycle == BillingCycle.Monthly ? price : null);
    }

    /// <summary>Creates the product of a new offer in the plugin's group, creating the group for its first one.</summary>
    /// <param name="pluginId">The owning plugin.</param>
    /// <param name="pluginName">The plugin's name, the name of its group.</param>
    /// <param name="name">The product's name.</param>
    /// <param name="description">The product's description.</param>
    /// <param name="sku">The product's SKU.</param>
    /// <param name="prices">The prices per currency.</param>
    /// <param name="spec">The offer's specification.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The new product's id, or the command's refusal.</returns>
    private async Task<Result<int>> CreateAsync(
        string pluginId,
        string pluginName,
        string name,
        string? description,
        string sku,
        IReadOnlyList<ProductPriceDto> prices,
        PluginOfferSpec spec,
        CancellationToken ct)
    {
        var groupId = await OwnedGroupAsync(pluginId, ct);
        if (groupId is null)
        {
            var groupName = pluginName.Length > GroupNameMaxLength ? pluginName[..GroupNameMaxLength] : pluginName;
            try
            {
                var group = await _bus.InvokeAsync<Result<int>>(
                    new CreateProductGroupCommand(groupName, null) { OwnerPluginId = pluginId }, ct);
                if (group.IsFailure)
                {
                    return group;
                }

                groupId = group.Value;
            }
            catch (ConcurrencyConflictException)
            {
                // Another save of the plugin created the group between the read and the write.
                groupId = await OwnedGroupAsync(pluginId, ct);
                if (groupId is null)
                {
                    throw;
                }
            }
        }

        return await _bus.InvokeAsync<Result<int>>(
            new CreateProductCommand(
                groupId.Value, name, description, null, null, null, ProductType.Digital, prices, null,
                Sku: sku, Metadata: spec.Metadata, IsHidden: !spec.Active)
            {
                Sale = new PluginSale(pluginId, spec.Key),
            },
            ct);
    }
}
