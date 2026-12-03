using System.Text;
using Innovayse.Hostpanel.Domain.Orders.Enums;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Application.Orders.Common;

/// <summary>DTO representing a single item in a place-order request.</summary>
/// <param name="ProductId">FK to the product being ordered; serialized as <c>productId</c>.</param>
/// <param name="BillingCycle">The billing cycle.</param>
/// <param name="Domain">Optional domain name for hosting or domain registration items.</param>
/// <param name="Hostname">Optional hostname for VPS/server products.</param>
/// <param name="DomainAction">
/// The domain action. Null for hosting items. A renew line names a domain this client already
/// owns; the other two name one they are acquiring.
/// </param>
/// <param name="EppCode">EPP authorization code for domain transfers.</param>
/// <param name="Years">Domain registration/transfer/renewal period in years (1 to 10).</param>
/// <param name="ExtendedAttributes">
/// The registry's extra values by field key (see <c>GET /api/domains/fields</c>) for a register or transfer line, checked against
/// the fields the registrar plugin declares before the order is placed; absent for every other line. Printed masked, they can be
/// personal data.
/// </param>
/// <param name="Options">
/// The client's answers to the product's configurable option groups, one per group, on a product line only; checked
/// against the product's groups and priced before the order is placed. Absent or empty for none.
/// </param>
/// <param name="LocationId">
/// The location the client chose for a virtual server product that lets them choose, as <c>GET /api/public/products/{id}/locations</c>
/// lists it; checked against the product's allowed set and the platform's current list before the order is placed. Absent for
/// any other line.
/// </param>
/// <param name="LicenceBinding">
/// The IP address or host name a licence product is bound to, as the client typed it; the handler normalises it with the shared
/// licence validator and refuses a value it rejects. Absent for any other line.
/// </param>
/// <param name="SshPublicKey">
/// The SSH public key the client gave for a virtual server product, as typed; checked against the product's platform before the
/// order is placed (<c>PRODUCT_SSH_KEY_REQUIRED</c> when the platform creates servers only with a key and none is given,
/// <c>PRODUCT_SSH_KEY_INVALID</c> when it is not a public key) and stored in its canonical form. Absent for any other line.
/// </param>
public sealed record PlaceOrderItemDto(
    int ProductId,
    BillingCycle BillingCycle,
    string? Domain,
    string? Hostname,
    DomainAction? DomainAction = null,
    string? EppCode = null,
    int? Years = null,
    [property: SecretMember] IReadOnlyDictionary<string, string>? ExtendedAttributes = null,
    IReadOnlyList<PlaceOrderOptionDto>? Options = null,
    string? LocationId = null,
    string? LicenceBinding = null,
    string? SshPublicKey = null)
{
    /// <summary>Prints the record without its secret members; see <see cref="SecretMembers"/>.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns><see langword="true"/> when at least one member was written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        return SecretMembers.Print(this, builder);
    }
}
