using Innovayse.Hostpanel.Domain.Domains.Enums;

namespace Innovayse.Hostpanel.Application.Clients.Common;

/// <summary>A person an order names for one role of the domains it creates, as a client data export lists them.</summary>
/// <param name="Role">What the person answers for.</param>
/// <param name="FirstName">The person's first name.</param>
/// <param name="LastName">The person's last name.</param>
/// <param name="Phone">The phone number in E.164 form.</param>
/// <param name="Email">The person's email address.</param>
/// <param name="ShareWithRegistry">Whether the details may be sent to the registrar and the registry.</param>
/// <param name="PublishInWhois">Whether the details may be shown in the public WHOIS record.</param>
/// <param name="StatedAt">When the client stated the two answers.</param>
public sealed record ClientExportOrderDomainContactDto(
    DomainContactRole Role,
    string FirstName,
    string LastName,
    string Phone,
    string Email,
    bool ShareWithRegistry,
    bool PublishInWhois,
    DateTimeOffset StatedAt);
