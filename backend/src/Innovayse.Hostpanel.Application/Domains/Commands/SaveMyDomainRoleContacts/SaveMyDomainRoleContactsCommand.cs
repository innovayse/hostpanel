using Innovayse.Hostpanel.Application.Domains.Common;

namespace Innovayse.Hostpanel.Application.Domains.Commands.SaveMyDomainRoleContacts;

/// <summary>
/// Command to save the administrative, technical and financial contacts of one of the calling client's own domains. All three are
/// saved together, so a domain never holds only some of them.
/// </summary>
/// <remarks>
/// Carries a domain id but no client id: which account the domain must belong to is resolved inside
/// the handler from the credential, so the scoping cannot be separated from the message.
/// </remarks>
/// <param name="DomainId">Primary key of the domain, which must belong to the caller.</param>
/// <param name="Administrative">Who decides about the domain.</param>
/// <param name="Technical">Who looks after its name servers and DNS.</param>
/// <param name="Financial">Who answers for its payments.</param>
public sealed record SaveMyDomainRoleContactsCommand(
    int DomainId, DomainRoleContactInput Administrative, DomainRoleContactInput Technical, DomainRoleContactInput Financial);
