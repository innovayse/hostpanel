namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ReinstallService;

/// <summary>Staff command: reinstalls the account of a service from its package on the panel, keeping the account.</summary>
/// <param name="ServiceId">The service whose account is reinstalled.</param>
public sealed record ReinstallServiceCommand(int ServiceId);
