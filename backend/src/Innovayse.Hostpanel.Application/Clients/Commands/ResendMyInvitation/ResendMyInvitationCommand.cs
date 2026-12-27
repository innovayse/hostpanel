namespace Innovayse.Hostpanel.Application.Clients.Commands.ResendMyInvitation;

/// <summary>Command for a client mailing again an invitation to their own account. Names no account: the handler resolves the caller.</summary>
/// <param name="InvitationId">The invitation's primary key.</param>
public sealed record ResendMyInvitationCommand(int InvitationId);
