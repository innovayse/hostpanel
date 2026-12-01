using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.CreateMyServerConsole;

/// <summary>
/// Opens a web console session on the calling client's own virtual server, refusing every service that is not theirs, not Active or not
/// a virtual server.
/// </summary>
/// <remarks>
/// Whoever opens the address controls the server, so it is a credential: the gateway has already checked that it is an https address
/// without user info and that it expires soon, and it is answered once, never stored, logged or put in the audit entry. The platform is
/// asked only when the plugin that serves it declares the console capability; one that does not is refused with
/// <c>PANEL_OPERATION_NOT_SUPPORTED</c> without a call.
/// </remarks>
public sealed class CreateMyServerConsoleHandler
{
    /// <summary>The rule that says a client may only touch their own services.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Finds the virtual server of the service and refuses a service that has none to act on.</summary>
    private readonly VirtualServerTargetResolver _targets;

    /// <summary>Tells whether the plugin that serves the platform declares the console capability.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Creates the gateway configured for the service's platform server.</summary>
    private readonly IVirtualServerGatewayFactory _gateways;

    /// <summary>The module's data context, the unit of work the audit entry is saved in.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Writes the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Logs a platform failure without putting its detail on the wire.</summary>
    private readonly ILogger<CreateMyServerConsoleHandler> _logger;

    /// <summary>Initializes a new instance of <see cref="CreateMyServerConsoleHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only touch their own services.</param>
    /// <param name="targets">Finds the virtual server of the service and refuses a service that has none to act on.</param>
    /// <param name="router">Tells whether the plugin that serves the platform declares the console capability.</param>
    /// <param name="gateways">Creates the gateway configured for the service's platform server.</param>
    /// <param name="context">The module's data context, the unit of work the audit entry is saved in.</param>
    /// <param name="activity">Writes the client's activity log.</param>
    /// <param name="logger">Logs a platform failure without putting its detail on the wire.</param>
    public CreateMyServerConsoleHandler(
        IServiceOwnership ownership,
        VirtualServerTargetResolver targets,
        ServiceProvisioningRouter router,
        IVirtualServerGatewayFactory gateways,
        IHostpanelDbContext context,
        IActivityLogger activity,
        ILogger<CreateMyServerConsoleHandler> logger)
    {
        _ownership = ownership;
        _targets = targets;
        _router = router;
        _gateways = gateways;
        _context = context;
        _activity = activity;
        _logger = logger;
    }

    /// <summary>Handles <see cref="CreateMyServerConsoleCommand"/>.</summary>
    /// <param name="cmd">The command. It names no account: this acts on the caller's own service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The console address and when it expires, or <c>SERVICE_NOT_FOUND</c> when the service is not the caller's, when no such service
    /// exists, or when the caller has no client record, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_VIRTUAL_SERVER</c>,
    /// <c>SERVICE_NOT_PROVISIONED</c>, <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or <c>SERVICE_NO_SERVER_ASSIGNED</c> when the service is
    /// not a server to act on, <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the platform has no console, the platform's own refusal code
    /// (<see cref="PanelErrorCodes"/>), or <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>.
    /// </returns>
    /// <exception cref="UnauthorizedAccessException">Thrown when the request carries no subject.</exception>
    public async Task<Result<VirtualServerConsoleDto>> HandleAsync(CreateMyServerConsoleCommand cmd, CancellationToken ct)
    {
        var ownership = await _ownership.RequireOwnedByCallerAsync(cmd.ServiceId, ct);
        if (ownership.IsFailure)
        {
            return Result<VirtualServerConsoleDto>.FailureCode(ownership.ErrorCode!);
        }

        var target = await _targets.ResolveAsync(cmd.ServiceId, ct);
        if (target.IsFailure)
        {
            return Result<VirtualServerConsoleDto>.FailureCode(target.ErrorCode!);
        }

        var server = target.Value!;
        if (!_router.SupportsConsole(server.Server))
        {
            return Result<VirtualServerConsoleDto>.FailureCode(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        }

        var console = await PanelCall.RunAsync(
            () => _gateways.CreateFor(server.Server).CreateConsoleAsync(new VirtualServerOrder(server.ServiceId, server.ProvisioningRef), ct),
            _logger, "Opening a console on a virtual server", server.ServiceId, server.Server.Id, ct,
            HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
        if (console.IsFailure)
        {
            return console;
        }

        await _activity.RecordAsync(
            new ActivityLogEntry(server.ClientId, $"Opened the console of the virtual server of service #{server.ServiceId}"), ct);
        await _context.SaveChangesAsync(ct);
        return console;
    }
}
