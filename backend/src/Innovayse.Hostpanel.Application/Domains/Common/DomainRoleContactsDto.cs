using Innovayse.Hostpanel.Application.Clients.Common;

namespace Innovayse.Hostpanel.Application.Domains.Common;

/// <summary>
/// The administrative, technical and financial contacts of a domain, kept in the panel. The registrant is not among them, see
/// <see cref="DomainContactDto"/>.
/// </summary>
/// <param name="Administrative">Who decides about the domain, or <see langword="null"/> when nobody was saved yet.</param>
/// <param name="Technical">Who looks after its name servers and DNS, or <see langword="null"/> when nobody was saved yet.</param>
/// <param name="Financial">Who answers for its payments, or <see langword="null"/> when nobody was saved yet.</param>
public sealed record DomainRoleContactsDto(
    ContactPersonDto? Administrative, ContactPersonDto? Technical, ContactPersonDto? Financial);
