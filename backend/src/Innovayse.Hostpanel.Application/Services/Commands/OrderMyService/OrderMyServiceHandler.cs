using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Application.Provisioning.Queries.ResolveOrderLocation;
using Innovayse.Hostpanel.Application.Services.Commands.OrderService;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Services.Commands.OrderMyService;

/// <summary>Resolves the caller's client record, then orders the service for it.</summary>
public sealed class OrderMyServiceHandler
{
    /// <summary>Wolverine bus the order is dispatched through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Resolves the account the caller acts for, owner or linked user.</summary>
    private readonly IClientAccess _access;

    /// <summary>Initializes the handler.</summary>
    /// <param name="bus">Wolverine bus the order is dispatched through.</param>
    /// <param name="access">Resolves the account the caller acts for, owner or linked user.</param>
    public OrderMyServiceHandler(IMessageBus bus, IClientAccess access)
    {
        _bus = bus;
        _access = access;
    }

    /// <summary>Orders a service for the account the caller acts for.</summary>
    /// <param name="cmd">The product and billing cycle.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The new service id, <c>CLIENT_PROFILE_NOT_FOUND</c>, <c>CLIENT_SUSPENDED</c> or <c>CLIENT_CLOSED</c> when the account
    /// may not order, <c>PRODUCT_LOCATION_INVALID</c> or a platform failure when the location cannot be resolved, or the order's own refusal
    /// (<c>LICENCE_BINDING_INVALID</c> for a licence product without a valid address among them).
    /// </returns>
    public async Task<Result<int>> HandleAsync(OrderMyServiceCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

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

        // A purchase made once is bought through the checkout, which invoices it: ordered directly it would be a pending
        // service nothing ever bills, and nothing could cancel.
        var products = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(new GetProductsByIdsQuery([cmd.ProductId]), ct);
        if (products.IsFailure)
        {
            return Result<int>.FailureCode(products.ErrorCode!);
        }

        if (products.Value!.Any(p => p.IsOneTime))
        {
            return Result<int>.FailureCode(HostpanelErrorCodes.PRODUCT_ONE_TIME_CHECKOUT_ONLY);
        }

        // Placed like an order line: the product's fixed location, or the client's choice the platform still offers.
        var location = await _bus.InvokeAsync<Result<string?>>(new ResolveOrderLocationQuery(cmd.ProductId, cmd.LocationId), ct);
        if (location.IsFailure)
        {
            return Result<int>.FailureCode(location.ErrorCode!);
        }

        // The amounts are never the caller's to set: null makes the order handler price the
        // service from the product in the client's own currency.
        return await _bus.InvokeAsync<Result<int>>(
            new OrderServiceCommand(
                clientId.Value, cmd.ProductId, cmd.BillingCycle, null, null, cmd.PaymentMethod, cmd.Domain, LocationId: location.Value,
                SshPublicKey: cmd.SshPublicKey, LicenceBinding: cmd.LicenceBinding),
            ct);
    }
}
