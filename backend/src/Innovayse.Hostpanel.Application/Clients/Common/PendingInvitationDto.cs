namespace Innovayse.Hostpanel.Application.Clients.Common;

/// <summary>
/// An invitation to a client account that nobody has accepted yet, as the portal and staff list it. It deliberately
/// carries no token: the link is the invitee's credential and only ever travels in the mail.
/// </summary>
/// <param name="Id">The invitation's primary key.</param>
/// <param name="Email">The invited address.</param>
/// <param name="FirstName">The invitee's first name.</param>
/// <param name="LastName">The invitee's last name.</param>
/// <param name="Permissions">The permissions acceptance grants, as a bit-flags integer.</param>
/// <param name="CreatedAt">When the invitation was created, UTC.</param>
/// <param name="ExpiresAt">When the link stops being accepted, UTC.</param>
/// <param name="IsExpired">Whether that moment has passed.</param>
public sealed record PendingInvitationDto(
    int Id,
    string Email,
    string FirstName,
    string LastName,
    int Permissions,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    bool IsExpired);
