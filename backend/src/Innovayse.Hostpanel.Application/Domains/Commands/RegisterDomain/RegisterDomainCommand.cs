using System.Text;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Application.Domains.Commands.RegisterDomain;

/// <summary>Command to register a new domain name for a client.</summary>
/// <param name="ClientId">The client requesting domain registration.</param>
/// <param name="DomainName">Fully-qualified domain name to register (e.g. "example.com").</param>
/// <param name="Years">Number of years to register the domain for (1 to 10).</param>
/// <param name="WhoisPrivacy">Whether to enable WHOIS privacy on registration.</param>
/// <param name="AutoRenew">Whether the panel renews the domain itself (its own renewal flag); never sent to the registrar.</param>
/// <param name="Nameserver1">Primary nameserver hostname; null to use registrar defaults.</param>
/// <param name="Nameserver2">Secondary nameserver hostname; null to use registrar defaults.</param>
/// <param name="FirstPaymentAmount">One-time registration cost to record on the domain.</param>
/// <param name="RecurringAmount">Recurring renewal price to record on the domain.</param>
/// <param name="PaymentMethod">Payment method label to record on the domain; null if not set.</param>
/// <param name="PriceCurrency">ISO 4217 code of the currency the amounts are in (the paid order's currency); null bills in the client's billing currency.</param>
/// <param name="RegistrarAutoRenew">
/// Whether to switch auto renew on at the registrar. It is a separate setting from <paramref name="AutoRenew"/>, off unless asked for,
/// so a domain the panel renews is not also renewed by the registrar.
/// </param>
/// <param name="ExtendedAttributes">The registry's extra values by field key (see <c>GET /api/domains/fields</c>), checked against the fields the registrar plugin declares; empty or absent for none. Printed masked, they can be personal data.</param>
/// <param name="OrderId">
/// The order whose line registers the domain, set only by order fulfilment and stored on the domain so a retry of the line
/// can tell the registration it made from a domain the client holds from elsewhere. Never bound from a request body.
/// </param>
/// <param name="RoleContacts">
/// The people named for the domain's roles, set only by order fulfilment: stored on the domain, and sent to the registrar where
/// they agreed to it. <see langword="null"/> when nobody was named. Never bound from a request body.
/// </param>
public sealed record RegisterDomainCommand(
    int ClientId,
    string DomainName,
    int Years,
    bool WhoisPrivacy,
    bool AutoRenew,
    string? Nameserver1,
    string? Nameserver2,
    decimal FirstPaymentAmount = 0,
    decimal RecurringAmount = 0,
    string? PaymentMethod = null,
    string? PriceCurrency = null,
    bool RegistrarAutoRenew = false,
    [property: SecretMember] IReadOnlyDictionary<string, string>? ExtendedAttributes = null,
    [property: JsonIgnore] int? OrderId = null,
    [property: JsonIgnore, SecretMember] IReadOnlyList<DomainRoleAssignment>? RoleContacts = null)
{
    /// <summary>Prints the record without its secret members; see <see cref="SecretMembers"/>.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns><see langword="true"/> when at least one member was written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        return SecretMembers.Print(this, builder);
    }
}
