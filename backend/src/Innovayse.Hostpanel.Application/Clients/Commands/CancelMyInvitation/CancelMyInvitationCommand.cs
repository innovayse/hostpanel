namespace Innovayse.Hostpanel.Application.Clients.Commands.CancelMyInvitation;

/// <summary>Command for a client withdrawing an invitation to their own account. Names no account: the handler resolves the caller.</summary>
/// <param name="InvitationId">The invitation's primary key.</param>
public sealed record CancelMyInvitationCommand(int InvitationId);
