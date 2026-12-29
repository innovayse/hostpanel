using Innovayse.Hostpanel.Domain.Clients;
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

        return Collect(
            domain.RoleContacts
                .Where(contact => contact.ShareConsentAt is not null)
                .ToDictionary(
                    contact => contact.Role,
                    contact => new ContactPerson(contact.FirstName, contact.LastName, contact.Phone, contact.Email)),
            registrant);
    }

    /// <summary>Collects the contacts named for a domain that is being registered or transferred in which may be sent to its registrar.</summary>
    /// <param name="assignments">The people named, one per role; <see langword="null"/> when nobody was.</param>
    /// <param name="registrant">The registrant, whose organization and address stand for the roles: the panel keeps none for them.</param>
    /// <returns>The contacts whose holder agreed to be shared.</returns>
    public static DomainRoleContactDetails Shared(IReadOnlyCollection<DomainRoleAssignment>? assignments, DomainContact registrant) =>
        Collect(
            (assignments ?? []).Where(assignment => assignment.Consent.ShareWithRegistry)
                .ToDictionary(assignment => assignment.Role, assignment => assignment.Person),
            registrant);

    /// <summary>Gives every person who may be shared the registrant's organization and address.</summary>
    /// <param name="people">The people who may be shared, by role.</param>
    /// <param name="registrant">The registrant.</param>
    /// <returns>The contacts, without one for a role nobody may be shared for.</returns>
    private static DomainRoleContactDetails Collect(Dictionary<DomainContactRole, ContactPerson> people, DomainContact registrant)
    {
        ArgumentNullException.ThrowIfNull(registrant);

        return new DomainRoleContactDetails(
            For(DomainContactRole.Administrative), For(DomainContactRole.Technical), For(DomainContactRole.Financial));

        DomainContact? For(DomainContactRole role) =>
            people.TryGetValue(role, out var person)
                ? registrant with { FirstName = person.FirstName, LastName = person.LastName, Phone = person.Phone ?? registrant.Phone, Email = person.Email }
                : null;
    }
}
