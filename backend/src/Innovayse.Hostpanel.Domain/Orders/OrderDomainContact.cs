using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Domains.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;

namespace Innovayse.Hostpanel.Domain.Orders;

/// <summary>
/// The person an order names for one role (administrative, technical or financial contact) of the domains it registers or
/// transfers in. Owned by the <see cref="Order"/> aggregate, which keeps at most one per role; a domain the order creates
/// takes over its own copy.
/// </summary>
public sealed class OrderDomainContact : BaseEntity
{
    /// <summary>Gets the FK to the owning order.</summary>
    public int OrderId { get; private set; }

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

    /// <summary>Gets whether the person's details may be sent to the registrar and the registry.</summary>
    public bool ShareWithRegistry { get; private set; }

    /// <summary>Gets whether the person's details may be shown in the public WHOIS record.</summary>
    public bool PublishInWhois { get; private set; }

    /// <summary>Gets when the client stated what the person agreed to.</summary>
    public DateTimeOffset StatedAt { get; private set; }

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private OrderDomainContact() { }

    /// <summary>Creates the contact of one role.</summary>
    /// <param name="assignment">The person, their role and what they agreed to.</param>
    /// <exception cref="ArgumentException">The name, the phone number or the email address is blank.</exception>
    internal OrderDomainContact(DomainRoleAssignment assignment)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        ArgumentException.ThrowIfNullOrWhiteSpace(assignment.Person.FirstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(assignment.Person.LastName);
        ArgumentException.ThrowIfNullOrWhiteSpace(assignment.Person.Phone);
        ArgumentException.ThrowIfNullOrWhiteSpace(assignment.Person.Email);

        Role = assignment.Role;
        FirstName = assignment.Person.FirstName;
        LastName = assignment.Person.LastName;
        Phone = assignment.Person.Phone;
        Email = assignment.Person.Email;
        ShareWithRegistry = assignment.Consent.ShareWithRegistry;
        PublishInWhois = assignment.Consent.PublishInWhois;
        StatedAt = assignment.Consent.StatedAt;
    }

    /// <summary>Gets the person as a domain the order creates takes them over; the consent keeps its date.</summary>
    /// <returns>The person, their role and what they agreed to.</returns>
    public DomainRoleAssignment ToAssignment() =>
        new(Role, new ContactPerson(FirstName, LastName, Phone, Email), new DomainRoleContactConsent(ShareWithRegistry, PublishInWhois, StatedAt));
}
