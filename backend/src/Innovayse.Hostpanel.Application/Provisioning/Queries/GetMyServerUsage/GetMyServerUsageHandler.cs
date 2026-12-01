using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.GetMyServerUsage;

/// <summary>
/// Reads the live state and resource use of the calling client's own virtual server, refusing every service that is not theirs, not
/// Active or not a virtual server.
/// </summary>
public sealed class GetMyServerUsageHandler
{
    /// <summary>The rule that says a client may only reach their own services.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Finds the virtual server of the service and refuses a service that has none to act on.</summary>
    private readonly VirtualServerTargetResolver _targets;

    /// <summary>Creates the gateway configured for the service's platform server.</summary>
    private readonly IVirtualServerGatewayFactory _gateways;

    /// <summary>Logs a platform failure without putting its detail on the wire.</summary>
    private readonly ILogger<GetMyServerUsageHandler> _logger;

    /// <summary>Initializes a new instance of <see cref="GetMyServerUsageHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only reach their own services.</param>
    /// <param name="targets">Finds the virtual server of the service and refuses a service that has none to act on.</param>
    /// <param name="gateways">Creates the gateway configured for the service's platform server.</param>
    /// <param name="logger">Logs a platform failure without putting its detail on the wire.</param>
    public GetMyServerUsageHandler(
        IServiceOwnership ownership,
        VirtualServerTargetResolver targets,
        IVirtualServerGatewayFactory gateways,
        ILogger<GetMyServerUsageHandler> logger)
    {
        _ownership = ownership;
        _targets = targets;
        _gateways = gateways;
        _logger = logger;
    }

    /// <summary>Handles <see cref="GetMyServerUsageQuery"/>.</summary>
    /// <param name="query">The query. It names no account: this acts on the caller's own service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The reading, or <c>SERVICE_NOT_FOUND</c> when the service is not the caller's, when no such service exists, or when the caller has
    /// no client record, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_VIRTUAL_SERVER</c>, <c>SERVICE_NOT_PROVISIONED</c>,
    /// <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or <c>SERVICE_NO_SERVER_ASSIGNED</c> when the service is not a server to read, the
    /// platform's own refusal code (<see cref="PanelErrorCodes"/>), or <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>.
    /// </returns>
    /// <exception cref="UnauthorizedAccessException">Thrown when the request carries no subject.</exception>
    public async Task<Result<VirtualServerUsageDto>> HandleAsync(GetMyServerUsageQuery query, CancellationToken ct)
    {
        var ownership = await _ownership.RequireOwnedByCallerAsync(query.ServiceId, ct);
        if (ownership.IsFailure)
        {
            return Result<VirtualServerUsageDto>.FailureCode(ownership.ErrorCode!);
        }

        var target = await _targets.ResolveAsync(query.ServiceId, ct);
        if (target.IsFailure)
        {
            return Result<VirtualServerUsageDto>.FailureCode(target.ErrorCode!);
        }

        var server = target.Value!;
        return await PanelCall.RunAsync(
            () => _gateways.CreateFor(server.Server).GetUsageAsync(new VirtualServerOrder(server.ServiceId, server.ProvisioningRef), ct),
            _logger, "Reading the usage of a virtual server", server.ServiceId, server.Server.Id, ct,
            HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
    }
}
