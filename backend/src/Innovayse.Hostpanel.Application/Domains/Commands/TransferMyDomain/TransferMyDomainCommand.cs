using System.Text;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Domains.Common;
using Innovayse.Hostpanel.Application.Orders.Common;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Application.Domains.Commands.TransferMyDomain;

/// <summary>Command for a client to transfer a domain in to their own account.</summary>
/// <remarks>
/// <para>
/// Carries no client id. Which account the transferred domain lands on is resolved from the
/// credential, so the scoping cannot be separated from the message the way an id in the body
/// can. The admin route that may transfer a domain in for any client dispatches
/// <c>TransferDomainCommand</c> directly, and that command <b>does</b> name a client, which
/// is precisely why a client-facing route must not reach it.
/// </para>
/// <para>
/// It answers a <see cref="PlaceOrderResultDto"/> rather than a domain id because a transfer-in
/// is a purchase. See <see cref="TransferMyDomainHandler"/> for why the registrar is not called
/// until the invoice is paid.
/// </para>
/// </remarks>
/// <param name="DomainName">Fully-qualified domain name to transfer in.</param>
/// <param name="EppCode">Authorization/EPP code obtained from the losing registrar.</param>
/// <param name="Years">Registration period to buy with the transfer (1-10).</param>
/// <param name="PaymentMethod">Payment gateway module the client chose to pay the invoice with.</param>
/// <param name="ExtendedAttributes">The registry's extra values by field key (see <c>GET /api/domains/fields</c>), checked against the fields the registrar plugin declares; empty or absent for none. Printed masked, they can be personal data.</param>
/// <param name="Payer">The person who pays, who need not be the account's owner; <see langword="null"/> takes the account's own details.</param>
/// <param name="DomainContacts">The administrative, technical and financial contacts of the domain; <see langword="null"/> names nobody, and the registrar then gets the registrant for every role.</param>
public sealed record TransferMyDomainCommand(
    string DomainName,
    string EppCode,
    int Years,
    string PaymentMethod,
    [property: SecretMember] IReadOnlyDictionary<string, string>? ExtendedAttributes = null,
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
