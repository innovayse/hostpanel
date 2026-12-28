using Innovayse.Hostpanel.Application.Clients.Common;

namespace Innovayse.Hostpanel.Application.Domains.Common;

/// <summary>The holder of one role of a domain as the client sends it, with what the person agreed to.</summary>
/// <param name="FirstName">The person's first name.</param>
/// <param name="LastName">The person's last name.</param>
/// <param name="Phone">The phone number with its country code.</param>
/// <param name="Email">The person's email address.</param>
/// <param name="ShareWithRegistry">Whether the details may be sent to the registrar and the registry; not agreed when absent.</param>
/// <param name="PublishInWhois">Whether the details may be shown in the public WHOIS record; not agreed when absent.</param>
public sealed record DomainRoleContactInput(
    string FirstName,
    string LastName,
    string? Phone,
    string Email,
    bool ShareWithRegistry = false,
    bool PublishInWhois = false)
{
    /// <summary>Gets the person without what they agreed to.</summary>
    /// <returns>The person.</returns>
    public ContactPersonDto ToPerson() => new(FirstName, LastName, Phone, Email);
}
