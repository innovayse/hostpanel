using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Application.Services.Extensions;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>
/// Finds the certificate of a service and the authority account it is ordered on, and refuses a service that has none. The one
/// place every certificate use case settles what the service must be. Ownership is not decided here; a client use case settles
/// it first, through <see cref="IServiceOwnership"/>.
/// </summary>
public sealed class CertificateTargetResolver
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the service from the Services module and the server from the Admin module.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Tells whether a server is an authority account.</summary>
    private readonly ICertificateGatewayFactory _gateways;

    /// <summary>Initializes a new instance of the <see cref="CertificateTargetResolver"/> class.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">Reads the service from the Services module and the server from the Admin module.</param>
    /// <param name="gateways">Tells whether a server is an authority account.</param>
    public CertificateTargetResolver(IHostpanelDbContext context, IMessageBus bus, ICertificateGatewayFactory gateways)
    {
        _context = context;
        _bus = bus;
        _gateways = gateways;
    }

    /// <summary>Resolves the certificate of a service.</summary>
    /// <param name="serviceId">The client service.</param>
    /// <param name="requireActive">Whether the service must be Active, as it must for every client action.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The certificate with its service and account, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_ACTIVE</c>,
    /// <c>SERVICE_NOT_CERTIFICATE</c> when the service has no certificate, <c>SERVICE_NO_SERVER_ASSIGNED</c> when its account is
    /// gone, or <c>SERVER_NOT_CERTIFICATE</c> when no certificate plugin serves the account's module.
    /// </returns>
    public async Task<Result<CertificateTarget>> ResolveAsync(int serviceId, bool requireActive, CancellationToken ct)
    {
        // The service belongs to the Services module, so it is asked through its query.
        var service = await _bus.FindServiceBriefAsync(serviceId, ct);
        if (service is null)
        {
            return Result<CertificateTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        if (requireActive && service.Status is not ServiceStatus.Active)
        {
            return Result<CertificateTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_ACTIVE);
        }

        var order = await _context.CertificateOrders.FirstOrDefaultAsync(o => o.ServiceId == serviceId, ct);
        if (order is null)
        {
            return Result<CertificateTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_CERTIFICATE);
        }

        var server = await _bus.FindServerAsync(order.ServerId, ct);
        if (server is null)
        {
            return Result<CertificateTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NO_SERVER_ASSIGNED);
        }

        return _gateways.IsCertificateServer(server)
            ? Result<CertificateTarget>.Success(new CertificateTarget(service, order, server) { CanRevoke = _gateways.CanRevoke(server) })
            : Result<CertificateTarget>.FailureCode(HostpanelErrorCodes.SERVER_NOT_CERTIFICATE);
    }
}
