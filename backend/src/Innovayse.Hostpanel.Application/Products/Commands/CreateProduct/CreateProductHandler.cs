using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Limits;
using Innovayse.Hostpanel.Application.Products.Extensions;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Products.Commands.CreateProduct;

/// <summary>Creates a new product in a product group and persists it.</summary>
public sealed class CreateProductHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Resolves the base currency the legacy price fields and columns are in.</summary>
    private readonly IPayerCurrencyResolver _payerCurrency;

    /// <summary>Reads the current moment.</summary>
    private readonly IClock _clock;

    /// <summary>Refuses the product when the installation already holds as many as the operator allows.</summary>
    private readonly InstanceLimitGuard _limits;

    /// <summary>Tells whether the panel behind a server group supports reseller accounts.</summary>
    private readonly IProductResellerSupport _reseller;

    /// <summary>
    ///     Initializes the handler.
    /// </summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="payerCurrency">Resolves the base currency the legacy price fields and columns are in.</param>
    /// <param name="clock">Reads the current moment.</param>
    /// <param name="limits">Refuses the product when the installation already holds as many as the operator allows.</param>
    /// <param name="reseller">Tells whether the panel behind a server group supports reseller accounts.</param>
    public CreateProductHandler(
        IHostpanelDbContext context, IPayerCurrencyResolver payerCurrency, IClock clock, InstanceLimitGuard limits, IProductResellerSupport reseller)
    {
        _limits = limits;
        _reseller = reseller;
        _context = context;
        _payerCurrency = payerCurrency;
        _clock = clock;
    }

    /// <summary>
    ///     Handles the command.
    /// </summary>
    /// <param name="cmd">The product to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The newly created product id, <c>PRODUCT_GROUP_NOT_FOUND</c> when the group does not exist, or
    /// <c>PRODUCT_SKU_ALREADY_IN_USE</c> when another product already holds the SKU, or <c>INSTANCE_PRODUCT_LIMIT_REACHED</c> when the
    /// installation already holds as many products as <c>Limits:MaxProducts</c> allows, or <c>PRODUCT_RESELLER_NOT_SUPPORTED</c> when the
    /// product asks for reseller accounts and the panel behind its server group does not support them.
    /// </returns>
    public async Task<Result<int>> HandleAsync(CreateProductCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var groupExists = await _context.ProductGroups.AnyAsync(g => g.Id == cmd.GroupId, ct);
        if (!groupExists)
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.PRODUCT_GROUP_NOT_FOUND);
        }

        if (cmd.Sku is not null && await _context.ProductSkuInUseAsync(cmd.Sku, excludingId: null, ct))
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.PRODUCT_SKU_ALREADY_IN_USE);
        }

        if (cmd.ProvisionAsReseller && !await _reseller.SupportsAsync(cmd.ServerGroupId, ct))
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.PRODUCT_RESELLER_NOT_SUPPORTED);
        }

        // The operator's cap on products. Its lock on the count is held until the product is saved and committed below, so a
        // parallel create counts this one; with no cap set the scope holds nothing.
        await using var limit = await _limits.EnterProductsAsync(ct);
        if (limit.IsReached)
        {
            return Result<int>.FailureCode(limit.ErrorCode);
        }

        var prices = await _payerCurrency.ResolveProductPricesAsync(
            cmd.Prices, cmd.MonthlyPrice, cmd.AnnualPrice, existing: null, ct);

        // The legacy single-currency columns are kept one release so a rollback and the admin
        // services grid still read real numbers: they mirror the base-currency prices.
        var product = Product.Create(
            cmd.GroupId, cmd.Name, cmd.Description, cmd.Website, cmd.Slug, cmd.PackageName, cmd.Type,
            prices.BaseMonthly, prices.BaseAnnual, _clock.UtcNow, cmd.ServerGroupId, cmd.IsFeatured, cmd.SortOrder);
        product.ReplacePrices(prices.CurrencyPrices, prices.ReplaceAllCurrencies);
        product.SetSku(cmd.Sku);
        if (cmd.Sale is { } sale)
        {
            product.OfferAsPluginSale(sale.PluginId, sale.OfferKey);
        }

        product.SetMetadata(cmd.Metadata);
        if (cmd.GracePeriodDays is { } gracePeriodDays)
        {
            product.SetGracePeriodDays(gracePeriodDays);
        }

        product.SetDigitalService(cmd.IsDigitalService);
        // 0 and null both mean unlimited, which the aggregate stores as null.
        product.SetMaxActiveServices(cmd.MaxActiveServices is > 0 ? cmd.MaxActiveServices : null);
        product.SetOnePerClient(cmd.OnePerClient);
        product.SetImages(cmd.ImageId, cmd.RebuildImageIds ?? []);
        product.SetLicenceProduct(cmd.LicenceProductId);
        product.SetCertificateServer(cmd.Type is ProductType.Ssl ? cmd.CertificateServerId : null);
        product.SetPanelOptions(ProductPanelOptions.From(cmd.PanelOptions));
        product.SetClientMayReinstall(cmd.ClientMayReinstall);
        product.SetAllowClientForcePowerOff(cmd.AllowClientForcePowerOff);
        product.SetProvisionAsReseller(cmd.ProvisionAsReseller);
        product.SetLocations(cmd.LocationIds ?? []);

        // Hidden is the Inactive status: the public catalogue and order paths only take active products.
        if (cmd.IsHidden)
        {
            product.Deactivate();
        }

        if (cmd.Trial is { } trial)
        {
            product.ConfigureTrial(trial.ToDomain());
        }

        if (cmd.IsFeatured)
        {
            await product.UnfeatureSiblingsAsync(_context, ct);
        }

        _context.Products.Add(product);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException) when (product.Sku is { } sku)
        {
            // Another writer took the SKU between the check above and this save, and the unique index
            // refused. Asked again rather than assumed: any other failed save is not this conflict and
            // must still surface as the error it is.
            _context.DiscardPendingChanges();
            if (await _context.ProductSkuInUseAsync(sku, excludingId: null, ct))
            {
                return Result<int>.FailureCode(HostpanelErrorCodes.PRODUCT_SKU_ALREADY_IN_USE);
            }

            throw;
        }

        await limit.CommitAsync(ct);
        return Result<int>.Success(product.Id);
    }
}
