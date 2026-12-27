namespace Innovayse.Hostpanel.Application.Clients.Queries.GetClientInvitations;

/// <summary>Query for the invitations to a client account that nobody has accepted yet.</summary>
/// <param name="ClientId">The client's primary key.</param>
public sealed record GetClientInvitationsQuery(int ClientId);
