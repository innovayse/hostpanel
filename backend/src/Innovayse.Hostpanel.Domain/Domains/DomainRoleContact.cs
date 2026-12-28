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

    /// <summary>
    /// Gets when the client stated that the person's details may be sent to the registrar and the registry;
    /// <see langword="null"/> when nobody agreed, and the details then stay in the panel.
    /// </summary>
    public DateTimeOffset? ShareConsentAt { get; private set; }

    /// <summary>Gets whether the person's details may be shown in the public WHOIS record.</summary>
    public bool PublishInWhois { get; private set; }

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private DomainRoleContact() { }

    /// <summary>Creates the contact of one role, owned by the specified domain.</summary>
    /// <param name="domainId">FK to the owning domain.</param>
    /// <param name="role">What the person answers for.</param>
    /// <param name="person">The person.</param>
    /// <param name="consent">What the person agreed to, or <see langword="null"/> when nothing was stated.</param>
    /// <exception cref="ArgumentException">The name, the phone number or the email address is blank.</exception>
    internal DomainRoleContact(int domainId, DomainContactRole role, ContactPerson person, DomainRoleContactConsent? consent)
    {
        DomainId = domainId;
        Role = role;
        Replace(person, consent);
    }

    /// <summary>Puts another person, or the same one with corrected details, in the role.</summary>
    /// <param name="person">The person who holds the role from now on.</param>
    /// <param name="consent">
    /// What the person agreed to, or <see langword="null"/> when nothing was stated, which withdraws an earlier consent. The date
    /// of a consent stays while the same person with the same details keeps agreeing.
    /// </param>
    /// <exception cref="ArgumentException">The name, the phone number or the email address is blank.</exception>
    internal void Replace(ContactPerson person, DomainRoleContactConsent? consent)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentException.ThrowIfNullOrWhiteSpace(person.FirstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(person.LastName);
        ArgumentException.ThrowIfNullOrWhiteSpace(person.Phone);
        ArgumentException.ThrowIfNullOrWhiteSpace(person.Email);

        var unchanged = FirstName == person.FirstName && LastName == person.LastName && Phone == person.Phone && Email == person.Email;
        ShareConsentAt = consent is { ShareWithRegistry: true } ? (unchanged ? ShareConsentAt : null) ?? consent.StatedAt : null;
        PublishInWhois = consent is { PublishInWhois: true };

        FirstName = person.FirstName;
        LastName = person.LastName;
        Phone = person.Phone;
        Email = person.Email;
    }
}
