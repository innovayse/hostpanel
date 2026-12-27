namespace Innovayse.Hostpanel.Application.Clients.Commands.CancelInvitation;

/// <summary>Command to withdraw an unaccepted invitation.</summary>
/// <param name="ClientId">The account the invitation must belong to.</param>
/// <param name="InvitationId">The invitation's primary key.</param>
public sealed record CancelInvitationCommand(int ClientId, int InvitationId);
