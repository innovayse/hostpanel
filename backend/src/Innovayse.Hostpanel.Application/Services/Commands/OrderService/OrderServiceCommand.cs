using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services;

namespace Innovayse.Hostpanel.Application.Services.Commands.OrderService;

/// <summary>Command to order a new service for a client.</summary>
/// <param name="ClientId">The client placing the order.</param>
/// <param name="ProductId">The product being ordered.</param>
/// <param name="BillingCycle">The billing cycle.</param>
/// <param name="FirstPaymentAmount">
/// One-time amount charged on the first invoice. <see langword="null"/> means "read it from the
/// product's price in the client's currency"; <c>0</c> is a genuinely free first period (a
/// promotion, a free tier) as snapshotted on the order line, and is honoured as such.
/// </param>
/// <param name="RecurringAmount">
/// Amount charged on each renewal invoice. <see langword="null"/> means "read it from the
/// product's price in the client's currency"; <c>0</c> is a genuinely free renewal.
/// </param>
/// <param name="PaymentMethod">
/// Payment module id the order was placed with (a plugin's module id, or
/// <see cref="Billing.Constants.BuiltInPaymentModules.BankTransfer"/>).
/// </param>
/// <param name="Domain">Domain name to pre-fill, when purchased alongside hosting.</param>
/// <param name="FirstInvoiceId">
/// The order's invoice the first payment is charged on, or <see langword="null"/> when the service
/// is ordered without one. A client may set the service up only once this invoice is paid in full.
/// </param>
/// <param name="OrderItemId">
/// The order line the service is bought on, or <see langword="null"/> when it is not ordered through a line. The service
/// is stored with it, and ordering again for the same line answers with the service that already exists instead of
/// creating a second one, so a retried line never provisions or bills twice.
/// </param>
/// <param name="Trial">
/// The product's trial rules when the service is ordered as a free trial, or <see langword="null"/> for an ordinary
/// service. A trial service starts with its trial running, and the client's one trial of the product is recorded in the
/// same transaction, so a second trial of it is refused with <c>ORDER_TRIAL_ALREADY_USED</c>.
/// </param>
/// <param name="Options">
/// The configurable options the order line sold, stored on the service; their recurring amounts are already part of
/// <paramref name="RecurringAmount"/>. <see langword="null"/> for none.
/// </param>
/// <param name="LocationId">
/// The location the order line resolved for the service's virtual server, stored on the service and sent when it is
/// provisioned; <see langword="null"/> for the platform's default.
/// </param>
/// <param name="LicenceBinding">
/// The address a licence is bound to, as given. Required for a licence product (<c>LICENCE_BINDING_INVALID</c> when missing or not a
/// public IP address or host name), normalised by the shared validator and stored on the service; ignored for any other product.
/// </param>
/// <param name="SshPublicKey">
/// The SSH public key the service's virtual server is created with, as typed. The handler checks it against the product's platform:
/// it refuses a key that is not a public key and, for a platform that creates servers only with a key, a missing one
/// (<c>PRODUCT_SSH_KEY_REQUIRED</c>); the service stores the canonical form and it is sent when the server is provisioned.
/// <see langword="null"/> for none.
/// </param>
public sealed record OrderServiceCommand(int ClientId, int ProductId, BillingCycle BillingCycle,
    decimal? FirstPaymentAmount, decimal? RecurringAmount, string? PaymentMethod = null,
    string? Domain = null, int? FirstInvoiceId = null, int? OrderItemId = null,
    ProductTrial? Trial = null, IReadOnlyList<ServiceOptionTerms>? Options = null, string? LocationId = null, string? LicenceBinding = null,
    string? SshPublicKey = null);
