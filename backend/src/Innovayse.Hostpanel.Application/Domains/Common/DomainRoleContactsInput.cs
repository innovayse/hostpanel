using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Domains.Enums;

namespace Innovayse.Hostpanel.Application.Domains.Common;

/// <summary>
/// The administrative, technical and financial contacts an order names for the domains it registers or transfers in. All three
/// are named together, so a domain never holds only some of them.
/// </summary>
/// <param name="Administrative">Who decides about the domain.</param>
/// <param name="Technical">Who looks after its name servers and DNS.</param>
/// <param name="Financial">Who answers for its payments.</param>
public sealed record DomainRoleContactsInput(
    DomainRoleContactInput Administrative, DomainRoleContactInput Technical, DomainRoleContactInput Financial)
{
    /// <summary>Gets the people by role in the form they are stored in.</summary>
    /// <param name="phones">Parses the phone numbers into the form they are stored in.</param>
    /// <param name="now">The moment the client stated what the people agreed to.</param>
    /// <returns>One person per role.</returns>
    public IReadOnlyList<DomainRoleAssignment> ToAssignments(IPhoneNumberNormalizer phones, DateTimeOffset now)
    {
        return
        [
            Assign(DomainContactRole.Administrative, Administrative),
            Assign(DomainContactRole.Technical, Technical),
            Assign(DomainContactRole.Financial, Financial),
        ];

        DomainRoleAssignment Assign(DomainContactRole role, DomainRoleContactInput input) =>
            new(role, input.ToPerson().ToStored(phones), new DomainRoleContactConsent(input.ShareWithRegistry, input.PublishInWhois, now));
    }
}
