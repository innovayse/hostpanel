namespace Innovayse.Hostpanel.Application.Domains.Common;

/// <summary>The saved holder of one role of a domain, with what they agreed to.</summary>
/// <param name="FirstName">The person's first name.</param>
/// <param name="LastName">The person's last name.</param>
/// <param name="Phone">The phone number in E.164 form.</param>
/// <param name="Email">The person's email address.</param>
/// <param name="ShareWithRegistry">Whether the details may be sent to the registrar and the registry.</param>
/// <param name="ShareConsentAt">When the client stated that they may be sent, or <see langword="null"/> when they may not.</param>
/// <param name="PublishInWhois">Whether the details may be shown in the public WHOIS record.</param>
public sealed record DomainRoleContactDto(
    string FirstName,
    string LastName,
    string Phone,
    string Email,
    bool ShareWithRegistry,
    DateTimeOffset? ShareConsentAt,
    bool PublishInWhois);
