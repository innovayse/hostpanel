using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>Finds a server and refuses, with a code, one that is not a licence vendor's reseller account.</summary>
public sealed class LicenceServerResolver
{
    /// <summary>The bus the server is read through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Tells whether the server's module is a licence one.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Initializes a new instance of the <see cref="LicenceServerResolver"/> class.</summary>
    /// <param name="bus">The bus the server is read through.</param>
    /// <param name="router">Tells whether the server's module is a licence one.</param>
    public LicenceServerResolver(IMessageBus bus, ServiceProvisioningRouter router)
    {
        _bus = bus;
        _router = router;
    }

    /// <summary>Resolves a licence reseller account.</summary>
    /// <param name="serverId">The server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The server, <c>SERVER_NOT_FOUND</c> when the id names none, or <c>SERVER_NOT_LICENCE</c> when no licence plugin serves its module.</returns>
    public async Task<Result<ServerConnectionDto>> ResolveAsync(int serverId, CancellationToken ct)
    {
        var server = await _bus.FindServerAsync(serverId, ct);
        if (server is null)
        {
            return Result<ServerConnectionDto>.FailureCode(HostpanelErrorCodes.SERVER_NOT_FOUND);
        }

        return _router.IsLicence(server)
            ? Result<ServerConnectionDto>.Success(server)
            : Result<ServerConnectionDto>.FailureCode(HostpanelErrorCodes.SERVER_NOT_LICENCE);
    }
}
