using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Domains.Enums;

namespace Innovayse.Hostpanel.Domain.Domains;

/// <summary>A person named for one role of a domain that is not registered yet, with what they agreed to.</summary>
/// <param name="Role">What the person answers for.</param>
/// <param name="Person">The person, with a phone number.</param>
/// <param name="Consent">What the person agreed to.</param>
public sealed record DomainRoleAssignment(DomainContactRole Role, ContactPerson Person, DomainRoleContactConsent Consent);
