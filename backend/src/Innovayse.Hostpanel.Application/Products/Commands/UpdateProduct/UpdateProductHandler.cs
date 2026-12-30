using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Extensions;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Products.Commands.UpdateProduct;

/// <summary>Updates an existing product's details and prices.</summary>
public sealed class UpdateProductHandler
{
    /// <summary>Amount written to a legacy price column when the product has no base-currency price for that cycle.</summary>
    private const decimal NoPrice = 0m;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the base currency the legacy price fields and columns are in.</summary>
    private readonly IPayerCurrencyResolver _payerCurrency;

    /// <summary>Tells whether the panel behind a server group supports reseller accounts.</summary>
    private readonly IProductResellerSupport _reseller;

    /// <summary>
    ///     Initializes the handler.
    /// </summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="payerCurrency">Resolves the base currency the legacy price fields and columns are in.</param>
    /// <param name="reseller">Tells whether the panel behind a server group supports reseller accounts.</param>
    public UpdateProductHandler(IHostpanelDbContext context, IPayerCurrencyResolver payerCurrency, IProductResellerSupport reseller)
    {
        _reseller = reseller;
        _context = context;
        _payerCurrency = payerCurrency;
    }

    /// <summary>
    ///     Handles the command.
    /// </summary>
    /// <param name="cmd">The product's new details and prices.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, <c>PRODUCT_NOT_FOUND</c> when the id names no product, or
    /// <c>PRODUCT_SKU_ALREADY_IN_USE</c> when another product already holds the SKU, <c>PRODUCT_SKU_OWNED_BY_PLUGIN</c> when
    /// the SKU of a plugin's offer is changed, or <c>PRODUCT_RESELLER_NOT_SUPPORTED</c> when the
    /// product would provision reseller accounts and the panel behind its server group does not support them.
    /// </returns>
    public async Task<Result> HandleAsync(UpdateProductCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var product = await _context.Products.Include(p => p.Prices).FirstOrDefaultAsync(p => p.Id == cmd.Id, ct);
        if (product is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.PRODUCT_NOT_FOUND);
        }

        // The plugin believes a removed offer is gone; only its own save brings it back.
        if (cmd.IsHidden == false && product.IsOfferRemoved && !cmd.RestoresOffer)
        {
            return Result.FailureCode(HostpanelErrorCodes.PRODUCT_OFFER_REMOVED);
        }

        // A null SKU keeps the stored one, so only a SKU actually sent is checked; a blank one clears.
        if (cmd.Sku is not null && await _context.ProductSkuInUseAsync(cmd.Sku, product.Id, ct))
        {
            return Result.FailureCode(HostpanelErrorCodes.PRODUCT_SKU_ALREADY_IN_USE);
        }

        // A plugin finds its paid lines by the SKU it gave the offer, so staff cannot change it.
        if (product.OwnerPluginId is not null && cmd.Sku is not null && ProductSku.Normalize(cmd.Sku) != product.Sku)
        {
            return Result.FailureCode(HostpanelErrorCodes.PRODUCT_SKU_OWNED_BY_PLUGIN);
        }

        // Asked of the product as it will be stored, so moving a reseller product to a group whose panel cannot honour it is refused too.
        if ((cmd.ProvisionAsReseller ?? product.ProvisionAsReseller) && !await _reseller.SupportsAsync(cmd.ServerGroupId, ct))
        {
            return Result.FailureCode(HostpanelErrorCodes.PRODUCT_RESELLER_NOT_SUPPORTED);
        }

        var prices = await _payerCurrency.ResolveProductPricesAsync(
            cmd.Prices, cmd.MonthlyPrice, cmd.AnnualPrice, product, ct);
        product.ReplacePrices(prices.CurrencyPrices, prices.ReplaceAllCurrencies);

        // The legacy single-currency columns are kept one release so a rollback and the admin
        // services grid still read real numbers: they mirror the base-currency prices as stored
        // after this save, so a legacy-form save that touched only one cycle is reflected too.
        product.Update(
            cmd.Name, cmd.Description, cmd.Website, cmd.Slug, cmd.PackageName,
            product.PriceFor(prices.BaseCurrencyCode, BillingCycle.Monthly) ?? NoPrice,
            product.PriceFor(prices.BaseCurrencyCode, BillingCycle.Annual) ?? NoPrice,
            cmd.ServerGroupId,
            cmd.IsFeatured,
            cmd.SortOrder);

        if (cmd.Sku is not null)
        {
            product.SetSku(cmd.Sku);
        }

        if (cmd.Metadata is not null)
        {
            product.SetMetadata(cmd.Metadata);
        }

        if (cmd.GracePeriodDays is { } gracePeriodDays)
        {
            product.SetGracePeriodDays(gracePeriodDays);
        }

        if (cmd.IsDigitalService is { } isDigitalService)
        {
            product.SetDigitalService(isDigitalService);
        }

        // Null keeps the stored cap; 0 clears it to unlimited.
        if (cmd.MaxActiveServices is { } maxActiveServices)
        {
            product.SetMaxActiveServices(maxActiveServices == 0 ? null : maxActiveServices);
        }

        if (cmd.OnePerClient is { } onePerClient)
        {
            product.SetOnePerClient(onePerClient);
        }

        // Null keeps the stored image or list; an empty one clears it.
        if (cmd.ImageId is not null || cmd.RebuildImageIds is not null)
        {
            product.SetImages(cmd.ImageId ?? product.ImageId, cmd.RebuildImageIds ?? product.RebuildImageIds);
        }

        if (cmd.PanelOptions is not null)
        {
            product.SetPanelOptions(ProductPanelOptions.From(cmd.PanelOptions));
        }

        if (cmd.ClientMayReinstall is { } clientMayReinstall)
        {
            product.SetClientMayReinstall(clientMayReinstall);
        }

        if (cmd.AllowClientForcePowerOff is { } allowClientForcePowerOff)
        {
            product.SetAllowClientForcePowerOff(allowClientForcePowerOff);
        }

        if (cmd.ProvisionAsReseller is { } provisionAsReseller)
        {
            product.SetProvisionAsReseller(provisionAsReseller);
        }

        if (cmd.LicenceProductId is not null)
        {
            product.SetLicenceProduct(cmd.LicenceProductId);
        }

        // Kept only on a certificate product: a product whose type changed away from Ssl drops the account it no longer uses.
        if (product.Type is not ProductType.Ssl)
        {
            product.SetCertificateServer(null);
        }
        else if (cmd.CertificateServerId is { } certificateServerId)
        {
            product.SetCertificateServer(certificateServerId);
        }

        if (cmd.LocationIds is not null)
        {
            product.SetLocations(cmd.LocationIds);
        }

        if (cmd.RestoresOffer)
        {
            product.RestoreOffer();
        }

        // Hidden is the Inactive status; null leaves the status as stored.
        if (cmd.IsHidden == true)
        {
            product.Deactivate();
        }
        else if (cmd.IsHidden == false)
        {
            product.Activate();
        }

        // Null trial settings keep the stored ones, so a caller that does not know the field never changes them.
        if (cmd.Trial is { } trial)
        {
            product.ConfigureTrial(trial.ToDomain());
        }

        if (cmd.IsFeatured == true)
        {
            await product.UnfeatureSiblingsAsync(_context, ct);
        }

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) when (cmd.Sku is not null && product.Sku is { } sku)
        {
            // Another writer took the SKU between the check above and this save, and the unique index
            // refused. Read before the discard below puts the stored SKU back on the product, and asked
            // again rather than assumed: any other failed save is not this conflict and must still
            // surface as the error it is.
            _context.DiscardPendingChanges();
            if (await _context.ProductSkuInUseAsync(sku, product.Id, ct))
            {
                return Result.FailureCode(HostpanelErrorCodes.PRODUCT_SKU_ALREADY_IN_USE);
            }

            throw;
        }

        return Result.Success();
    }
}
