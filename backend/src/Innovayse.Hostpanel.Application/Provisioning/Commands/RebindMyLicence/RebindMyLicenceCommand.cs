using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RebindMyLicence;

/// <summary>Moves the licence behind one service to another IP address or host name, for the client who owns the service.</summary>
/// <param name="ServiceId">Client service primary key.</param>
/// <param name="Binding">The new IP address or host name, as typed; the handler normalises it with the validator the plugins share.</param>
public sealed record RebindMyLicenceCommand(int ServiceId, string Binding) : ICallerScopedServiceMessage;
