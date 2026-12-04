namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RebindLicence;

/// <summary>Moves the licence behind one service to another IP address or host name, for staff.</summary>
/// <param name="ServiceId">Client service primary key.</param>
/// <param name="Binding">The new IP address or host name, as typed; the handler normalises it with the validator the plugins share.</param>
public sealed record RebindLicenceCommand(int ServiceId, string Binding);
