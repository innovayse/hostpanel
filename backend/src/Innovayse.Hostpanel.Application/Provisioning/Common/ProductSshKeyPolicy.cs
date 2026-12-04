using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Domain.Ssh;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// Whether the platform behind a product creates a server only with an SSH public key, and the check of the key an order carries.
/// The one place the order screens and every order path (the client's order, a trial, the cart's checkout, staff creating a service)
/// learn that, so an order the platform would refuse for a missing key is refused when it is placed, not when it is provisioned.
/// </summary>
/// <remarks>
/// The answer follows the plugin's declared capability, never a platform's name. A product that names a server group is judged by the
/// platform server the group would place it on; a product without a group by the one platform its servers run on, and one whose
/// servers run on several (staff then choose) or on none is judged not to require a key, as the provisioning step refuses such an
/// order for its own reason.
/// </remarks>
public sealed class ProductSshKeyPolicy
{
    /// <summary>Reads the product from the Products module.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Picks the platform server a product would be placed on.</summary>
    private readonly IServerSelector _servers;

    /// <summary>Tells whether the plugin that serves a server's module declares the capability.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Initializes a new instance of the <see cref="ProductSshKeyPolicy"/> class.</summary>
    /// <param name="bus">Reads the product from the Products module.</param>
    /// <param name="servers">Picks the platform server a product would be placed on.</param>
    /// <param name="router">Tells whether the plugin that serves a server's module declares the capability.</param>
    public ProductSshKeyPolicy(IMessageBus bus, IServerSelector servers, ServiceProvisioningRouter router)
    {
        _bus = bus;
        _servers = servers;
        _router = router;
    }

    /// <summary>Tells whether a server of the product is created only with an SSH public key.</summary>
    /// <param name="productId">The product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether a key is required, or <c>PRODUCT_NOT_FOUND</c>.</returns>
    public async Task<Result<bool>> IsRequiredAsync(int productId, CancellationToken ct)
    {
        var products = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(new GetProductsByIdsQuery([productId]), ct);
        var product = products.Value?.FirstOrDefault();
        if (product is null)
        {
            return Result<bool>.FailureCode(HostpanelErrorCodes.PRODUCT_NOT_FOUND);
        }

        var supported = await _router.SupportedModulesAsync(ct);
        ServerConnectionDto? server;
        if (product.ServerGroupId is { } groupId)
        {
            server = await _servers.SelectFromGroupAsync(groupId, supported, ct);
        }
        else
        {
            var inUse = await _servers.ModulesInUseAsync(supported, ct);
            server = inUse.Count == 1 ? await _servers.SelectAsync(inUse, ct) : null;
        }

        return Result<bool>.Success(server is not null && _router.RequiresSshKey(server));
    }

    /// <summary>Checks the key an order carries against the product's platform and reduces it to its canonical line.</summary>
    /// <param name="productId">The ordered product.</param>
    /// <param name="requested">The key as the client or staff typed it, or <see langword="null"/> or blank for none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The canonical key, or <see langword="null"/> when none was given and none is required. Or <c>PRODUCT_SSH_KEY_INVALID</c> when
    /// the text is not an ED25519 public key (a private key is refused outright, and never echoed), <c>PRODUCT_SSH_KEY_REQUIRED</c>
    /// when the platform needs a key and none was given, or <c>PRODUCT_NOT_FOUND</c>.
    /// </returns>
    public async Task<Result<string?>> ResolveAsync(int productId, string? requested, CancellationToken ct)
    {
        var required = await IsRequiredAsync(productId, ct);
        if (required.IsFailure)
        {
            return Result<string?>.FailureCode(required.ErrorCode!);
        }

        if (string.IsNullOrWhiteSpace(requested))
        {
            return required.Value
                ? Result<string?>.FailureCode(HostpanelErrorCodes.PRODUCT_SSH_KEY_REQUIRED)
                : Result<string?>.Success(null);
        }

        return SshPublicKey.TryParse(requested, out var key, out _) && key is not null
            ? Result<string?>.Success(key.Canonical)
            : Result<string?>.FailureCode(HostpanelErrorCodes.PRODUCT_SSH_KEY_INVALID);
    }
}
