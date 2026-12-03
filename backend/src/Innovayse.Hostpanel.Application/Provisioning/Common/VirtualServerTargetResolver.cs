using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// Finds the virtual server a client action is to run on, and refuses a service that has none to act on. The one place every
/// client virtual server use case settles what the service must be before the platform is asked: written once so no use case can
/// skip a check. Ownership is not decided here; the use case settles it first, through <see cref="IServiceOwnership"/>.
/// </summary>
public sealed class VirtualServerTargetResolver
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the service's server from the Admin module.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Tells whether the server's module is served by a virtual server plugin.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Initializes a new instance of the <see cref="VirtualServerTargetResolver"/> class.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">Reads the service's server from the Admin module.</param>
    /// <param name="router">Tells whether the server's module is served by a virtual server plugin.</param>
    public VirtualServerTargetResolver(IHostpanelDbContext context, IMessageBus bus, ServiceProvisioningRouter router)
    {
        _context = context;
        _bus = bus;
        _router = router;
    }

    /// <summary>Resolves the virtual server of a service.</summary>
    /// <param name="serviceId">The client service, already known to belong to the caller.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The server to act on, or <c>SERVICE_NOT_FOUND</c> when the id names no service, <c>SERVICE_NOT_ACTIVE</c> when the service is not
    /// Active (a suspended or terminated server is never touched by its client), <c>SERVICE_NOT_PROVISIONED</c> or
    /// <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> when it holds no server, <c>SERVICE_NO_SERVER_ASSIGNED</c> when it has no usable platform
    /// server, or <c>SERVICE_NOT_VIRTUAL_SERVER</c> when the platform server is not served by a virtual server plugin.
    /// </returns>
    public async Task<Result<VirtualServerTarget>> ResolveAsync(int serviceId, CancellationToken ct)
    {
        var service = await _context.ClientServices.AsNoTracking().FirstOrDefaultAsync(s => s.Id == serviceId, ct);
        if (service is null)
        {
            return Result<VirtualServerTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        if (service.Status is not ServiceStatus.Active)
        {
            return Result<VirtualServerTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_ACTIVE);
        }

        var account = service.RequireHostingAccount();
        if (account.IsFailure)
        {
            return Result<VirtualServerTarget>.FailureCode(account.ErrorCode!);
        }

        var server = await _bus.FindServerAsync(service, ct);
        if (server is null)
        {
            return Result<VirtualServerTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NO_SERVER_ASSIGNED);
        }

        return _router.IsVirtualServer(server)
            ? Result<VirtualServerTarget>.Success(new VirtualServerTarget(
                service.Id, service.ClientId, service.ProductId, account.Value!, server, service.SshKeyOnly,
                service.SshPublicKey, _router.RequiresSshKey(server)))
            : Result<VirtualServerTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_VIRTUAL_SERVER);
    }
}
