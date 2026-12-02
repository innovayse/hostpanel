using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListMyServerImages;

/// <summary>
/// Lists the images the calling client's own virtual server can be rebuilt from (the platform's images, narrowed to the ones the
/// product allows), refusing every service that is not theirs, not Active
/// or not a virtual server.
/// </summary>
public sealed class ListMyServerImagesHandler
{
    /// <summary>The rule that says a client may only reach their own services.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Finds the virtual server of the service and refuses a service that has none to act on.</summary>
    private readonly VirtualServerTargetResolver _targets;

    /// <summary>Creates the gateway configured for the service's platform server.</summary>
    private readonly IVirtualServerGatewayFactory _gateways;

    /// <summary>Narrows the platform's images to the ones the service's product allows a rebuild from.</summary>
    private readonly VirtualServerRebuildImages _rebuildImages;

    /// <summary>Logs a platform failure without putting its detail on the wire.</summary>
    private readonly ILogger<ListMyServerImagesHandler> _logger;

    /// <summary>Initializes a new instance of <see cref="ListMyServerImagesHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only reach their own services.</param>
    /// <param name="targets">Finds the virtual server of the service and refuses a service that has none to act on.</param>
    /// <param name="gateways">Creates the gateway configured for the service's platform server.</param>
    /// <param name="rebuildImages">Narrows the platform's images to the ones the service's product allows a rebuild from.</param>
    /// <param name="logger">Logs a platform failure without putting its detail on the wire.</param>
    public ListMyServerImagesHandler(
        IServiceOwnership ownership,
        VirtualServerTargetResolver targets,
        IVirtualServerGatewayFactory gateways,
        VirtualServerRebuildImages rebuildImages,
        ILogger<ListMyServerImagesHandler> logger)
    {
        _ownership = ownership;
        _targets = targets;
        _gateways = gateways;
        _rebuildImages = rebuildImages;
        _logger = logger;
    }

    /// <summary>Handles <see cref="ListMyServerImagesQuery"/>.</summary>
    /// <param name="query">The query. It names no account: this acts on the caller's own service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The images, or <c>SERVICE_NOT_FOUND</c> when the service is not the caller's, when no such service exists, or when the caller has
    /// no client record, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_VIRTUAL_SERVER</c>, <c>SERVICE_NOT_PROVISIONED</c>,
    /// <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or <c>SERVICE_NO_SERVER_ASSIGNED</c> when the service is not a server to read, the
    /// platform's own refusal code (<see cref="PanelErrorCodes"/>), or <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>.
    /// </returns>
    /// <exception cref="UnauthorizedAccessException">Thrown when the request carries no subject.</exception>
    public async Task<Result<IReadOnlyList<VirtualServerImageDto>>> HandleAsync(ListMyServerImagesQuery query, CancellationToken ct)
    {
        var ownership = await _ownership.RequireOwnedByCallerAsync(query.ServiceId, ct);
        if (ownership.IsFailure)
        {
            return Result<IReadOnlyList<VirtualServerImageDto>>.FailureCode(ownership.ErrorCode!);
        }

        var target = await _targets.ResolveAsync(query.ServiceId, ct);
        if (target.IsFailure)
        {
            return Result<IReadOnlyList<VirtualServerImageDto>>.FailureCode(target.ErrorCode!);
        }

        var server = target.Value!;
        var images = await PanelCall.RunAsync(
            () => _gateways.CreateFor(server.Server).ListImagesAsync(ct),
            _logger, "Listing the images of a virtual server", server.ServiceId, server.Server.Id, ct,
            HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
        return images.IsFailure
            ? images
            : Result<IReadOnlyList<VirtualServerImageDto>>.Success(await _rebuildImages.AllowedAsync(server.ProductId, images.Value!, ct));
    }
}
