using System.Text;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Domains.Common;
using Innovayse.Hostpanel.Application.Orders.Common;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Application.Orders.Commands.PlaceOrder;

/// <summary>
/// Command to place a new order. Supports both authenticated clients and guest checkout
/// (by providing registration details).
/// </summary>
/// <remarks>
/// <para>
/// Carries no client id. A signed-in caller orders for their own account, resolved inside the
/// handler from the credential; a caller with no credential registers as part of checking out.
/// An id here would let anyone place an order, and the invoice that comes with it, against
/// somebody else's account.
/// </para>
/// <para>
/// The IP recorded on the order is likewise the handler's to read, not the caller's to state:
/// a value sent in the body is worth nothing as a record of where a checkout came from.
/// </para>
/// </remarks>
/// <param name="FirstName">Guest's first name (required for guest checkout).</param>
/// <param name="LastName">Guest's last name (required for guest checkout).</param>
/// <param name="Email">Guest's email address (required for guest checkout).</param>
/// <param name="Password">Guest's password (required for guest checkout).</param>
/// <param name="PhoneNumber">Guest's phone number, stored on the client record the order creates (optional).</param>
/// <param name="PaymentMethod">Payment gateway module name selected at checkout.</param>
/// <param name="Items">
/// One or more products to include in the order. For a bundle order (<paramref name="BundleId"/>) one line per
/// product of the bundle and, when the bundle includes a domain, one domain line (register or transfer).
/// </param>
/// <param name="Currency">
/// The currency the guest chose to be billed in; <see langword="null"/> means the base. Read
/// only when the order creates a client record: a client who already exists already has a
/// currency, and it is not the checkout's to change.
/// </param>
/// <param name="BundleId">
/// The product bundle the order is placed from; <see langword="null"/> for an order of single products. The bundle
/// must be active and <paramref name="Items"/> must be exactly its products (each once) plus one domain line when
/// it includes a domain. The registration period of that domain line is the bundle's, whatever the line sends.
/// </param>
/// <param name="Payer">
/// The person who pays, who need not be the account's owner; <see langword="null"/> takes the account's own details.
/// </param>
/// <param name="DomainContacts">
/// The administrative, technical and financial contacts of the domains the order registers or transfers in; <see langword="null"/>
/// names nobody, and the registrar then gets the registrant for every role. Not kept on an order without such a line.
/// </param>
public sealed record PlaceOrderCommand(
    string? FirstName,
    string? LastName,
    string? Email,
    string? Password,
    string? PhoneNumber,
    string PaymentMethod,
    IReadOnlyList<PlaceOrderItemDto> Items,
    string? Currency = null,
    int? BundleId = null,
    ContactPersonDto? Payer = null,
    DomainRoleContactsInput? DomainContacts = null)
{
    /// <summary>Prints the record without its secret members; see <see cref="SecretMembers"/>.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns><see langword="true"/> when at least one member was written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        return SecretMembers.Print(this, builder);
    }
}
