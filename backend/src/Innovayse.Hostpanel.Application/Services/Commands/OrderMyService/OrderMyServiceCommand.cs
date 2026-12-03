using Innovayse.Hostpanel.Domain.Products.Enums;

namespace Innovayse.Hostpanel.Application.Services.Commands.OrderMyService;

/// <summary>
/// Command for a client ordering a service for their own account. Names no account and no amount:
/// the handler resolves the caller and the price is read from the product.
/// </summary>
/// <param name="ProductId">The product being ordered.</param>
/// <param name="BillingCycle">The billing cycle.</param>
/// <param name="PaymentMethod">Payment method used, when the client chose one.</param>
/// <param name="Domain">Domain name to pre-fill, when purchased alongside hosting.</param>
/// <param name="LocationId">
/// The location the client chose for the service's virtual server, or <see langword="null"/> for none; resolved against the
/// product like an order line's.
/// </param>
/// <param name="SshPublicKey">
/// The SSH public key the client gave for the service's virtual server, or <see langword="null"/> for none. Required (<c>PRODUCT_SSH_KEY_REQUIRED</c>)
/// when the product's platform creates servers only with a key; refused (<c>PRODUCT_SSH_KEY_INVALID</c>) when it is not a public key.
/// </param>
/// <param name="LicenceBinding">
/// The public IP address or host name a licence product is bound to. Required for a licence product and refused
/// (<c>LICENCE_BINDING_INVALID</c>) when it is not one; ignored for any other product.
/// </param>
public sealed record OrderMyServiceCommand(
    int ProductId, BillingCycle BillingCycle, string? PaymentMethod = null, string? Domain = null, string? LocationId = null,
    string? SshPublicKey = null, string? LicenceBinding = null);
