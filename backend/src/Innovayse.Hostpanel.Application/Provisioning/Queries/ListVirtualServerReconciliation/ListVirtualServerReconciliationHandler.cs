using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListVirtualServerReconciliation;

/// <summary>
/// Lists the servers a virtual server platform holds and says, for each, which service of the host stands on it, and which service
/// points at a server the platform does not hold. It changes nothing on either side: what to do about a difference is the admin's.
/// </summary>
public sealed class ListVirtualServerReconciliationHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Finds the platform server and refuses one no virtual server plugin serves.</summary>
    private readonly VirtualServerServerResolver _servers;

    /// <summary>Creates the gateway configured for the platform server.</summary>
    private readonly IVirtualServerGatewayFactory _gateways;

    /// <summary>Logs a platform failure without putting its detail on the wire.</summary>
    private readonly ILogger<ListVirtualServerReconciliationHandler> _logger;

    /// <summary>Initializes a new instance of <see cref="ListVirtualServerReconciliationHandler"/>.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="servers">Finds the platform server and refuses one no virtual server plugin serves.</param>
    /// <param name="gateways">Creates the gateway configured for the platform server.</param>
    /// <param name="logger">Logs a platform failure without putting its detail on the wire.</param>
    public ListVirtualServerReconciliationHandler(
        IHostpanelDbContext context,
        VirtualServerServerResolver servers,
        IVirtualServerGatewayFactory gateways,
        ILogger<ListVirtualServerReconciliationHandler> logger)
    {
        _context = context;
        _servers = servers;
        _gateways = gateways;
        _logger = logger;
    }

    /// <summary>Handles <see cref="ListVirtualServerReconciliationQuery"/>.</summary>
    /// <param name="query">The platform server whose servers are listed.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The comparison (see <see cref="VirtualServerReconciliation"/>), or <c>SERVER_NOT_FOUND</c> when the id names no server,
    /// <c>SERVER_NOT_VIRTUAL_SERVER</c> when no virtual server plugin serves its module, the platform's own refusal code
    /// (<see cref="PanelErrorCodes"/>), including <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin cannot list its servers, or
    /// <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>.
    /// </returns>
    public async Task<Result<IReadOnlyList<VirtualServerReconciliationRowDto>>> HandleAsync(ListVirtualServerReconciliationQuery query, CancellationToken ct)
    {
        var server = await _servers.ResolveAsync(query.ServerId, ct);
        if (server.IsFailure)
        {
            return Result<IReadOnlyList<VirtualServerReconciliationRowDto>>.FailureCode(server.ErrorCode!);
        }

        var remote = await PanelCall.RunAsync(
            () => _gateways.CreateFor(server.Value!).ListServersAsync(ct),
            _logger, "Listing the servers of a virtual server platform", PanelCall.NoServiceId, server.Value!.Id, ct,
            HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
        if (remote.IsFailure)
        {
            return Result<IReadOnlyList<VirtualServerReconciliationRowDto>>.FailureCode(remote.ErrorCode!);
        }

        // The services that hold a server on this platform server: the rule of ClientService.HoldsHostingAccount, written for SQL.
        var services = await _context.ClientServices.AsNoTracking()
            .Where(s => s.ServerId == query.ServerId && s.ProvisioningRef != null && s.Status != ServiceStatus.Terminated)
            .ToListAsync(ct);
        return Result<IReadOnlyList<VirtualServerReconciliationRowDto>>.Success(
            VirtualServerReconciliation.Between(remote.Value!, services));
    }
}
