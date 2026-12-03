namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ReinstallMyService;

/// <summary>Client command: reinstalls the account of one of the caller's services, when its product allows it.</summary>
/// <param name="ServiceId">The service whose account is reinstalled.</param>
public sealed record ReinstallMyServiceCommand(int ServiceId);
