using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RunMyServerPowerAction;

/// <summary>
/// Command for a signed-in client to power one of their own virtual servers on or off, or to restart it. One command with the action
/// as data: the three actions differ only in what the platform is asked, never in who may ask or what the service must be.
/// </summary>
/// <remarks>
/// Carries a service id but no client id. Which account the service must belong to is resolved inside the handler from the
/// credential, so the scoping cannot be separated from the message the way an id in the body can.
/// </remarks>
/// <param name="ServiceId">Primary key of the service, which must belong to the caller.</param>
/// <param name="Action">The power action to run.</param>
public sealed record RunMyServerPowerActionCommand(int ServiceId, VirtualServerPowerAction Action) : ICallerScopedServiceMessage;
