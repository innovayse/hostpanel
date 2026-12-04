namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ForcePowerOffService;

/// <summary>
/// Cuts the power of the virtual server behind a client service at once, without a guest shutdown. The operator's counterpart of the
/// client's forced power off: staff are not held to the product's <c>AllowClientForcePowerOff</c> setting.
/// </summary>
/// <param name="ServiceId">The service primary key; the route id wins over any id in the body.</param>
public sealed record ForcePowerOffServiceCommand(int ServiceId);
