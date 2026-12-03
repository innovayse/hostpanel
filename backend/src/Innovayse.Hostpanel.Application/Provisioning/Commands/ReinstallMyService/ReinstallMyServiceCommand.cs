using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ReinstallMyService;

/// <summary>Client command: reinstalls the account of one of the caller's services, when its product allows it.</summary>
/// <param name="ServiceId">The service whose account is reinstalled, which must belong to the caller.</param>
public sealed record ReinstallMyServiceCommand(int ServiceId) : ICallerScopedServiceMessage;
