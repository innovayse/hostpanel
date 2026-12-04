namespace Innovayse.Hostpanel.Application.Clients.Commands.RecordClientEmailChanged;

/// <summary>
/// Command to record that a client's sign-in e-mail address changed outside this product (at an external sign-on provider),
/// so the consents given for the old address are withdrawn. Sent by the sign-on e-mail change detector; it has no route.
/// </summary>
/// <param name="ClientId">The client whose address changed.</param>
public sealed record RecordClientEmailChangedCommand(int ClientId);
