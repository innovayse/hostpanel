namespace Innovayse.Hostpanel.Application.Clients.Commands.ResendInvitation;

/// <summary>Command to mail an unaccepted invitation again, with a new link.</summary>
/// <param name="ClientId">The account the invitation must belong to.</param>
/// <param name="InvitationId">The invitation's primary key.</param>
public sealed record ResendInvitationCommand(int ClientId, int InvitationId);
