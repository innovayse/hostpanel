using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListVirtualServerLocations;

/// <summary>
/// Lists the locations a virtual server platform can create a server in, by asking the virtual server plugin that serves the server's module. A platform
/// that cannot list them answers <c>PANEL_OPERATION_NOT_SUPPORTED</c>, and the screen then leaves the location to the plugin's own setting.
/// </summary>
public sealed class ListVirtualServerLocationsHandler
{
    /// <summary>Finds the platform server and refuses one no virtual server plugin serves.</summary>
    private readonly VirtualServerServerResolver _servers;

    /// <summary>Creates the gateway configured for the platform server.</summary>
    private readonly IVirtualServerGatewayFactory _gateways;

    /// <summary>Logs a platform failure without putting its detail on the wire.</summary>
    private readonly ILogger<ListVirtualServerLocationsHandler> _logger;

    /// <summary>Initializes a new instance of <see cref="ListVirtualServerLocationsHandler"/>.</summary>
    /// <param name="servers">Finds the platform server and refuses one no virtual server plugin serves.</param>
    /// <param name="gateways">Creates the gateway configured for the platform server.</param>
    /// <param name="logger">Logs a platform failure without putting its detail on the wire.</param>
    public ListVirtualServerLocationsHandler(
        VirtualServerServerResolver servers, IVirtualServerGatewayFactory gateways, ILogger<ListVirtualServerLocationsHandler> logger)
    {
        _servers = servers;
        _gateways = gateways;
        _logger = logger;
    }

    /// <summary>Handles <see cref="ListVirtualServerLocationsQuery"/>.</summary>
    /// <param name="query">The platform server whose locations are listed.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The locations a product of the platform can place a server in. Or <c>SERVER_NOT_FOUND</c> when the id names no server, <c>SERVER_NOT_VIRTUAL_SERVER</c> when no virtual server plugin
    /// serves its module, the platform's own refusal code (<see cref="PanelErrorCodes"/>), including <c>PANEL_OPERATION_NOT_SUPPORTED</c>,
    /// or <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>.
    /// </returns>
    public async Task<Result<IReadOnlyList<VirtualServerLocationDto>>> HandleAsync(ListVirtualServerLocationsQuery query, CancellationToken ct)
    {
        var server = await _servers.ResolveAsync(query.ServerId, ct);
        if (server.IsFailure)
        {
            return Result<IReadOnlyList<VirtualServerLocationDto>>.FailureCode(server.ErrorCode!);
        }

        return await PanelCall.RunAsync(
            () => _gateways.CreateFor(server.Value!).ListLocationsAsync(ct),
            _logger, "Listing the locations of a virtual server platform", PanelCall.NoServiceId, server.Value!.Id, ct,
            HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
    }
}
