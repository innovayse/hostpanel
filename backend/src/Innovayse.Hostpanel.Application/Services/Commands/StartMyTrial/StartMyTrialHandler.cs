using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Auth.Queries.GetEmailVerified;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Extensions;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductCyclePrices;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Application.Provisioning.Queries.ResolveOrderLocation;
using Innovayse.Hostpanel.Application.Services.Commands.ActivateDigitalService;
using Innovayse.Hostpanel.Application.Services.Commands.OrderService;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Services.Commands.StartMyTrial;

/// <summary>Resolves the caller's client record, then starts the free trial of a product for it.</summary>
public sealed class StartMyTrialHandler
{
    /// <summary>Wolverine bus the trial is dispatched through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Resolves the account the caller acts for, owner or linked user.</summary>
    private readonly IClientAccess _access;

    /// <summary>Resolves the currency the account pays in.</summary>
    private readonly IPayerCurrencyResolver _payerCurrency;

    /// <summary>Logs a failed activation of a digital trial.</summary>
    private readonly ILogger<StartMyTrialHandler> _logger;

    /// <summary>Initializes the handler.</summary>
    /// <param name="bus">Wolverine bus the trial is dispatched through.</param>
    /// <param name="access">Resolves the account the caller acts for, owner or linked user.</param>
    /// <param name="payerCurrency">Resolves the currency the account pays in.</param>
    /// <param name="logger">Logs a failed activation of a digital trial.</param>
    public StartMyTrialHandler(IMessageBus bus, IClientAccess access, IPayerCurrencyResolver payerCurrency, ILogger<StartMyTrialHandler> logger)
    {
        _bus = bus;
        _access = access;
        _payerCurrency = payerCurrency;
        _logger = logger;
    }

    /// <summary>Starts the trial of a product for the account the caller acts for.</summary>
    /// <param name="cmd">The product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The new service id, <c>TRIAL_EMAIL_NOT_VERIFIED</c> when the caller's email is not verified, <c>CLIENT_PROFILE_NOT_FOUND</c>, <c>CLIENT_SUSPENDED</c> or <c>CLIENT_CLOSED</c> when the account
    /// may not order, <c>PRODUCT_NOT_FOUND</c>, <c>PRODUCT_NOT_AVAILABLE</c> when the product is not active,
    /// <c>PRODUCT_PRICE_UNAVAILABLE</c> when it has no priced billing cycle in the client's currency, <c>PRODUCT_TRIAL_NOT_AVAILABLE</c> when it offers no trial,
    /// <c>PRODUCT_LOCATION_INVALID</c> or a platform failure when the chosen location cannot be resolved, or the order's
    /// own refusal such as <c>ORDER_TRIAL_ALREADY_USED</c>. A failed activation of a digital trial is not a failure: the
    /// service and the trial record already exist, so the service id is returned and the service stays Pending.
    /// </returns>
    public async Task<Result<int>> HandleAsync(StartMyTrialCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        // A trial is given only to a verified email, so one person cannot take it again with throwaway accounts. An unknown
        // state counts as unverified: the check fails closed.
        var verified = await _bus.InvokeAsync<Result<EmailVerifiedDto>>(new GetEmailVerifiedQuery(), ct);
        if (verified.IsFailure || verified.Value?.Verified is not true)
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.TRIAL_EMAIL_NOT_VERIFIED);
        }

        var clientId = await _access.RequireClientIdAsync(ct);
        if (clientId.IsFailure)
        {
            return Result<int>.FailureCode(clientId.ErrorCode!);
        }

        var mayOrder = await _bus.EnsureClientMayTransactAsync(clientId.Value, ct);
        if (mayOrder.IsFailure)
        {
            return Result<int>.FailureCode(mayOrder.ErrorCode!);
        }

        var products = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(new GetProductsByIdsQuery([cmd.ProductId]), ct);
        var product = products.Value?.FirstOrDefault();
        if (product is null)
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.PRODUCT_NOT_FOUND);
        }

        if (product.Status != ProductStatus.Active)
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.PRODUCT_NOT_AVAILABLE);
        }

        if (!product.Trial.Enabled)
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.PRODUCT_TRIAL_NOT_AVAILABLE);
        }

        // The cheapest priced cycle carries the trial, so the conversion later knows what the client will pay. A price of
        // zero or less counts as unpriced; a tie goes to the earlier cycle in BillingCycle enum order (OrderBy is stable).
        var currency = await _payerCurrency.ForClientAsync(clientId.Value, ct);
        var lookups = Enum.GetValues<BillingCycle>().Select(c => new ProductCyclePriceLookup(product.Id, currency.Code, c)).ToList();
        var prices = await _bus.InvokeAsync<Result<IReadOnlyList<ProductCyclePriceDto>>>(new GetProductCyclePricesQuery(lookups), ct);
        var cheapest = (prices.Value ?? [])
            .Where(p => p.Amount is > 0)
            .OrderBy(p => p.Amount)
            .FirstOrDefault();
        if (cheapest is null)
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.PRODUCT_PRICE_UNAVAILABLE);
        }

        // The trial's server is placed exactly like an ordered one: the product's fixed location, or the client's choice
        // checked against the product's allowed set and what the platform offers right now.
        var location = await _bus.InvokeAsync<Result<string?>>(new ResolveOrderLocationQuery(product.Id, cmd.LocationId), ct);
        if (location.IsFailure)
        {
            return Result<int>.FailureCode(location.ErrorCode!);
        }

        // Never with an order line: a trial is started by the client, not fulfilled from an order.
        var ordered = await _bus.InvokeAsync<Result<int>>(
            new OrderServiceCommand(
                clientId.Value, cmd.ProductId, cheapest.Cycle, 0m, cheapest.Amount, Trial: product.Trial.ToDomain(),
                LocationId: location.Value, SshPublicKey: cmd.SshPublicKey),
            ct);
        if (ordered.IsFailure || product.Type != ProductType.Digital)
        {
            // A hosting trial stays Pending until the client runs the normal setup (POST api/me/services/{id}/setup).
            return ordered;
        }

        // A product with no hosting module has nothing to set up, so nothing else would ever activate its trial.
        // The service and the trial record are already stored, so a failed activation must not burn the trial: the
        // service stays Pending for staff or a retry, and the client still gets its id.
        var activated = await _bus.InvokeAsync<Result>(new ActivateDigitalServiceCommand(ordered.Value), ct);
        if (activated.IsFailure)
        {
            _logger.LogWarning(
                "Activation of digital trial service {ServiceId} (product {ProductId}, client {ClientId}) failed: {Reason}. " +
                "The service stays Pending and needs staff or a retry.",
                ordered.Value, product.Id, clientId.Value, activated.Error ?? activated.ErrorCode ?? "The operation failed.");
        }

        return ordered;
    }
}
