using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.CreateMyServerConsole;

/// <summary>
/// Command for a signed-in client to open a web console session on one of their own virtual servers. Every call issues a new address,
/// which is why it is a command and not a query.
/// </summary>
/// <remarks>
/// Carries a service id but no client id. Which account the service must belong to is resolved inside the handler from the
/// credential, so the scoping cannot be separated from the message the way an id in the body can.
/// </remarks>
/// <param name="ServiceId">Primary key of the service, which must belong to the caller.</param>
public sealed record CreateMyServerConsoleCommand(int ServiceId) : ICallerScopedServiceMessage;
