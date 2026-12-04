using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RunMyServerPowerAction;

/// <summary>
/// Runs a power action on the calling client's own virtual server, refusing every service that is not theirs, not Active or not a
/// virtual server.
/// </summary>
/// <remarks>
/// The ownership check lives here rather than at the endpoint, so it travels with the message: the platform is never asked before it
/// has run. A platform that is already in the wanted state answers success, so a repeated click is harmless.
/// </remarks>
public sealed class RunMyServerPowerActionHandler
{
    /// <summary>The rule that says a client may only touch their own services.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Finds the virtual server of the service and refuses a service that has none to act on.</summary>
    private readonly VirtualServerTargetResolver _targets;

    /// <summary>Creates the gateway configured for the service's platform server.</summary>
    private readonly IVirtualServerGatewayFactory _gateways;

    /// <summary>Decides whether the client may cut the power at once.</summary>
    private readonly ClientForcePowerOffPolicy _forcePowerOff;

    /// <summary>The module's data context, the unit of work the audit entry is saved in.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Writes the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Logs a platform failure without putting its detail on the wire.</summary>
    private readonly ILogger<RunMyServerPowerActionHandler> _logger;

    /// <summary>Initializes a new instance of <see cref="RunMyServerPowerActionHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only touch their own services.</param>
    /// <param name="targets">Finds the virtual server of the service and refuses a service that has none to act on.</param>
    /// <param name="gateways">Creates the gateway configured for the service's platform server.</param>
    /// <param name="forcePowerOff">Decides whether the client may cut the power at once.</param>
    /// <param name="context">The module's data context, the unit of work the audit entry is saved in.</param>
    /// <param name="activity">Writes the client's activity log.</param>
    /// <param name="logger">Logs a platform failure without putting its detail on the wire.</param>
    public RunMyServerPowerActionHandler(
        IServiceOwnership ownership,
        VirtualServerTargetResolver targets,
        IVirtualServerGatewayFactory gateways,
        ClientForcePowerOffPolicy forcePowerOff,
        IHostpanelDbContext context,
        IActivityLogger activity,
        ILogger<RunMyServerPowerActionHandler> logger)
    {
        _ownership = ownership;
        _targets = targets;
        _gateways = gateways;
        _forcePowerOff = forcePowerOff;
        _context = context;
        _activity = activity;
        _logger = logger;
    }

    /// <summary>Handles <see cref="RunMyServerPowerActionCommand"/>.</summary>
    /// <param name="cmd">The command. It names no account: this acts on the caller's own service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or <c>SERVICE_NOT_FOUND</c> when the service is not the caller's, when no such service exists, or when the caller has no
    /// client record, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_VIRTUAL_SERVER</c>, <c>SERVICE_NOT_PROVISIONED</c>,
    /// <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or <c>SERVICE_NO_SERVER_ASSIGNED</c> when the service is not a server to act on,
    /// <c>PANEL_OPERATION_NOT_SUPPORTED</c> when a forced power off is asked and the plugin or the product does not allow it, the
    /// platform's own refusal code (<see cref="PanelErrorCodes"/>), or <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>.
    /// </returns>
    /// <exception cref="UnauthorizedAccessException">Thrown when the request carries no subject.</exception>
    public async Task<Result> HandleAsync(RunMyServerPowerActionCommand cmd, CancellationToken ct)
    {
        var ownership = await _ownership.RequireOwnedByCallerAsync(cmd.ServiceId, ct);
        if (ownership.IsFailure)
        {
            return ownership;
        }

        var target = await _targets.ResolveAsync(cmd.ServiceId, ct);
        if (target.IsFailure)
        {
            return Result.FailureCode(target.ErrorCode!);
        }

        var server = target.Value!;

        // The same rule the capability answer offers the action by, so a request the portal never offers is refused here too.
        if (cmd.Action is VirtualServerPowerAction.ForcePowerOff && !await _forcePowerOff.IsAllowedAsync(server, ct))
        {
            return Result.FailureCode(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        }

        var outcome = await PanelCall.RunAsync(
            () => RunAsync(server, cmd.Action, ct),
            _logger, "Running a power action on a virtual server", server.ServiceId, server.Server.Id, ct,
            HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
        if (outcome.IsFailure)
        {
            return outcome;
        }

        await _activity.RecordAsync(
            new ActivityLogEntry(server.ClientId, $"{Describe(cmd.Action)} the virtual server of service #{server.ServiceId}"), ct);
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>Asks the platform for the action: the cut of the power has its own operation, the rest are one power order.</summary>
    /// <param name="server">The server to act on.</param>
    /// <param name="action">The action to run.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the platform did the work, found it done or accepted it.</returns>
    private Task RunAsync(VirtualServerTarget server, VirtualServerPowerAction action, CancellationToken ct)
    {
        var gateway = _gateways.CreateFor(server.Server);
        return action is VirtualServerPowerAction.ForcePowerOff
            ? gateway.PowerOffAsync(new VirtualServerOrder(server.ServiceId, server.ProvisioningRef), ct)
            : gateway.PowerAsync(new VirtualServerPowerOrder(server.ServiceId, server.ProvisioningRef, action), ct);
    }

    /// <summary>Words the action for the activity log.</summary>
    /// <param name="action">The action that was run.</param>
    /// <returns>The past tense of the action, capitalised.</returns>
    private static string Describe(VirtualServerPowerAction action)
    {
        return action switch
        {
            VirtualServerPowerAction.Start => "Started",
            VirtualServerPowerAction.Stop => "Stopped",
            VirtualServerPowerAction.Reboot => "Restarted",
            VirtualServerPowerAction.ForcePowerOff => "Forced the power off of",
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "The host does not know this power action."),
        };
    }
}
