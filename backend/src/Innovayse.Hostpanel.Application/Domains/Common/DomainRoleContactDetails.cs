using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Domains.Enums;

namespace Innovayse.Hostpanel.Application.Domains.Common;

/// <summary>
/// The administrative, technical and financial contacts a registrar gets beside the registrant. A role is
/// <see langword="null"/> when nobody was saved for it or the person did not agree to be shared; the registrar then gets the
/// registrant for it.
/// </summary>
/// <param name="Administrative">Who decides about the domain.</param>
/// <param name="Technical">Who looks after its name servers and DNS.</param>
/// <param name="Financial">Who answers for its payments.</param>
public sealed record DomainRoleContactDetails(DomainContact? Administrative, DomainContact? Technical, DomainContact? Financial)
{
    /// <summary>Collects the contacts of a domain that may be sent to its registrar.</summary>
    /// <param name="domain">The domain, with its role contacts loaded.</param>
    /// <param name="registrant">The registrant, whose organization and address stand for the roles: the panel keeps none for them.</param>
    /// <returns>The contacts whose holder agreed to be shared.</returns>
    public static DomainRoleContactDetails Shared(RegisteredDomain domain, DomainContact registrant)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(registrant);

        return new DomainRoleContactDetails(
            For(DomainContactRole.Administrative), For(DomainContactRole.Technical), For(DomainContactRole.Financial));

        DomainContact? For(DomainContactRole role) =>
            domain.RoleContacts.FirstOrDefault(contact => contact.Role == role) is { ShareConsentAt: not null } held
                ? registrant with { FirstName = held.FirstName, LastName = held.LastName, Phone = held.Phone, Email = held.Email }
                : null;
    }
}
