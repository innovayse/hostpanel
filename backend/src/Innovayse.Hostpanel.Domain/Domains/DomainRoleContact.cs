using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Domains.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Domains;

/// <summary>
/// The person who holds one role for a domain (administrative, technical or financial contact).
/// Owned by the <see cref="RegisteredDomain"/> aggregate, which keeps at most one per role. The registrant is not here: it is the
/// registrar's record, see <see cref="DomainContact"/>.
/// </summary>
public sealed class DomainRoleContact : BaseEntity
{
    /// <summary>Gets the FK to the owning domain.</summary>
    public int DomainId { get; private set; }

    /// <summary>Gets what the person answers for.</summary>
    public DomainContactRole Role { get; private set; }

    /// <summary>Gets the person's first name.</summary>
    public string FirstName { get; private set; } = string.Empty;

    /// <summary>Gets the person's last name.</summary>
    public string LastName { get; private set; } = string.Empty;

    /// <summary>Gets the person's phone number in E.164 form.</summary>
    public string Phone { get; private set; } = string.Empty;

    /// <summary>Gets the person's email address.</summary>
    public string Email { get; private set; } = string.Empty;

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private DomainRoleContact() { }

    /// <summary>Creates the contact of one role, owned by the specified domain.</summary>
    /// <param name="domainId">FK to the owning domain.</param>
    /// <param name="role">What the person answers for.</param>
    /// <param name="person">The person.</param>
    /// <exception cref="ArgumentException">The name, the phone number or the email address is blank.</exception>
    internal DomainRoleContact(int domainId, DomainContactRole role, ContactPerson person)
    {
        DomainId = domainId;
        Role = role;
        Replace(person);
    }

    /// <summary>Puts another person, or the same one with corrected details, in the role.</summary>
    /// <param name="person">The person who holds the role from now on.</param>
    /// <exception cref="ArgumentException">The name, the phone number or the email address is blank.</exception>
    internal void Replace(ContactPerson person)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentException.ThrowIfNullOrWhiteSpace(person.FirstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(person.LastName);
        ArgumentException.ThrowIfNullOrWhiteSpace(person.Phone);
        ArgumentException.ThrowIfNullOrWhiteSpace(person.Email);

        FirstName = person.FirstName;
        LastName = person.LastName;
        Phone = person.Phone;
        Email = person.Email;
    }
}
