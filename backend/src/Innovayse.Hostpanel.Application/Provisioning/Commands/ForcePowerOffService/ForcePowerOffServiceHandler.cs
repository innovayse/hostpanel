using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ForcePowerOffService;

/// <summary>
/// Cuts the power of the virtual server behind a service for staff, refusing a service that is not Active or not a virtual server.
/// </summary>
/// <remarks>
/// A plugin that does not declare the capability is refused with <c>PANEL_OPERATION_NOT_SUPPORTED</c> (409) before the platform is
/// called, by the same router check the client side uses. A platform that is already off answers success, so a repeated click is harmless.
/// </remarks>
public sealed class ForcePowerOffServiceHandler
{
    /// <summary>Finds the virtual server of the service and refuses a service that has none to act on.</summary>
    private readonly VirtualServerTargetResolver _targets;

    /// <summary>Tells whether the plugin that serves the platform declares the force power off.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Creates the gateway configured for the service's platform server.</summary>
    private readonly IVirtualServerGatewayFactory _gateways;

    /// <summary>The module's data context, the unit of work the log entry is saved in.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Writes the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Logs a platform failure without putting its detail on the wire.</summary>
    private readonly ILogger<ForcePowerOffServiceHandler> _logger;

    /// <summary>Initializes a new instance of <see cref="ForcePowerOffServiceHandler"/>.</summary>
    /// <param name="targets">Finds the virtual server of the service and refuses a service that has none to act on.</param>
    /// <param name="router">Tells whether the plugin that serves the platform declares the force power off.</param>
    /// <param name="gateways">Creates the gateway configured for the service's platform server.</param>
    /// <param name="context">The module's data context, the unit of work the log entry is saved in.</param>
    /// <param name="activity">Writes the client's activity log.</param>
    /// <param name="logger">Logs a platform failure without putting its detail on the wire.</param>
    public ForcePowerOffServiceHandler(
        VirtualServerTargetResolver targets,
        ServiceProvisioningRouter router,
        IVirtualServerGatewayFactory gateways,
        IHostpanelDbContext context,
        IActivityLogger activity,
        ILogger<ForcePowerOffServiceHandler> logger)
    {
        _targets = targets;
        _router = router;
        _gateways = gateways;
        _context = context;
        _activity = activity;
        _logger = logger;
    }

    /// <summary>Handles <see cref="ForcePowerOffServiceCommand"/>.</summary>
    /// <param name="cmd">The service whose server loses its power.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_VIRTUAL_SERVER</c>, <c>SERVICE_NOT_PROVISIONED</c>,
    /// <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or <c>SERVICE_NO_SERVER_ASSIGNED</c> when the service is not a server to act on, the
    /// platform's own refusal code (<see cref="PanelErrorCodes"/>, <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin cannot do it), or
    /// <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>.
    /// </returns>
    public async Task<Result> HandleAsync(ForcePowerOffServiceCommand cmd, CancellationToken ct)
    {
        var target = await _targets.ResolveAsync(cmd.ServiceId, ct);
        if (target.IsFailure)
        {
            return Result.FailureCode(target.ErrorCode!);
        }

        var server = target.Value!;
        if (!_router.SupportsForcePowerOff(server.Server))
        {
            return Result.FailureCode(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        }

        var outcome = await PanelCall.RunAsync(
            () => _gateways.CreateFor(server.Server).PowerOffAsync(new VirtualServerOrder(server.ServiceId, server.ProvisioningRef), ct),
            _logger, "Forcing the power off of a virtual server", server.ServiceId, server.Server.Id, ct,
            HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
        if (outcome.IsFailure)
        {
            return outcome;
        }

        await _activity.RecordAsync(
            new ActivityLogEntry(server.ClientId, $"Staff forced the power off of the virtual server of service #{server.ServiceId}"), ct);
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
