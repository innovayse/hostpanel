using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// Decides whether a client may cut the power of their virtual server at once. The one rule behind both the capability answer the
/// portal shows the action by and the use case that runs it, so what is offered and what is accepted can never disagree.
/// </summary>
/// <remarks>
/// Two things must hold: the plugin that serves the platform declares the capability, and the product the service was ordered from
/// allows it (<c>AllowClientForcePowerOff</c>, off by default). The operator is not held to the second: the admin use case does not ask.
/// </remarks>
public sealed class ClientForcePowerOffPolicy
{
    /// <summary>Tells whether the plugin that serves the platform declares the capability.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Reads the product's setting from the Products module.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Initializes a new instance of the <see cref="ClientForcePowerOffPolicy"/> class.</summary>
    /// <param name="router">Tells whether the plugin that serves the platform declares the capability.</param>
    /// <param name="bus">Reads the product's setting from the Products module.</param>
    public ClientForcePowerOffPolicy(ServiceProvisioningRouter router, IMessageBus bus)
    {
        _router = router;
        _bus = bus;
    }

    /// <summary>Tells whether a client may force the power off of the server.</summary>
    /// <param name="target">The virtual server, already known to belong to the caller.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the plugin supports the action and the product allows it to clients.</returns>
    public async Task<bool> IsAllowedAsync(VirtualServerTarget target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);

        // The plugin is asked first: it is a lookup in memory, the product is a query.
        if (!_router.SupportsForcePowerOff(target.Server))
        {
            return false;
        }

        var products = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(new GetProductsByIdsQuery([target.ProductId]), ct);
        return products.Value?.FirstOrDefault() is { AllowClientForcePowerOff: true };
    }
}
