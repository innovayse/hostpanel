using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// Finds the platform server an admin read of a virtual server platform is for (its plans, its images, the servers it holds), and
/// refuses one that no virtual server plugin serves. The one place the admin reads settle that before the platform is asked.
/// </summary>
public sealed class VirtualServerServerResolver
{
    /// <summary>Reads the server from the Admin module.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Tells whether the server's module is served by a virtual server plugin.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Initializes a new instance of the <see cref="VirtualServerServerResolver"/> class.</summary>
    /// <param name="bus">Reads the server from the Admin module.</param>
    /// <param name="router">Tells whether the server's module is served by a virtual server plugin.</param>
    public VirtualServerServerResolver(IMessageBus bus, ServiceProvisioningRouter router)
    {
        _bus = bus;
        _router = router;
    }

    /// <summary>Resolves a platform server.</summary>
    /// <param name="serverId">The server's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The server, <c>SERVER_NOT_FOUND</c> when the id names none, or <c>SERVER_NOT_VIRTUAL_SERVER</c> when its module is not served by
    /// a virtual server plugin.
    /// </returns>
    public async Task<Result<ServerConnectionDto>> ResolveAsync(int serverId, CancellationToken ct)
    {
        var server = await _bus.FindServerAsync(serverId, ct);
        if (server is null)
        {
            return Result<ServerConnectionDto>.FailureCode(HostpanelErrorCodes.SERVER_NOT_FOUND);
        }

        return _router.IsVirtualServer(server)
            ? Result<ServerConnectionDto>.Success(server)
            : Result<ServerConnectionDto>.FailureCode(HostpanelErrorCodes.SERVER_NOT_VIRTUAL_SERVER);
    }
}
