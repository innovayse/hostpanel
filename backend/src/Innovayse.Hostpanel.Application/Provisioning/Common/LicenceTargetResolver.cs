using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// Finds what a licence read or rebind needs for one service and refuses, with a code, every service it does not apply to: one that is
/// not issued, is not a licence, names no vendor product or has no licence reseller account behind it.
/// </summary>
public sealed class LicenceTargetResolver
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The bus the product and the server are read through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Tells whether the server's module is a licence one.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Initializes a new instance of the <see cref="LicenceTargetResolver"/> class.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">The bus the product and the server are read through.</param>
    /// <param name="router">Tells whether the server's module is a licence one.</param>
    public LicenceTargetResolver(IHostpanelDbContext context, IMessageBus bus, ServiceProvisioningRouter router)
    {
        _context = context;
        _bus = bus;
        _router = router;
    }

    /// <summary>Resolves the licence of a service.</summary>
    /// <param name="serviceId">The service.</param>
    /// <param name="requireActive">
    /// <see langword="true"/> for a change (the service must be Active); <see langword="false"/> for a read, which a Suspended service
    /// may also have.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The target, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_LICENCE</c>, <c>LICENCE_PRODUCT_MISSING</c>,
    /// <c>SERVICE_NOT_PROVISIONED</c> or <c>SERVICE_NO_SERVER_ASSIGNED</c>.
    /// </returns>
    public async Task<Result<LicenceTarget>> ResolveAsync(int serviceId, bool requireActive, CancellationToken ct)
    {
        var service = await _context.ClientServices.AsNoTracking().FirstOrDefaultAsync(s => s.Id == serviceId, ct);
        if (service is null)
        {
            return Result<LicenceTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        var products = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(new GetProductsByIdsQuery([service.ProductId]), ct);
        var product = products.Value?.FirstOrDefault();
        if (product is null || product.Type is not ProductType.Licence)
        {
            return Result<LicenceTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_LICENCE);
        }

        var allowed = requireActive
            ? service.Status is ServiceStatus.Active
            : service.Status is ServiceStatus.Active or ServiceStatus.Suspended;
        if (!allowed)
        {
            return Result<LicenceTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_ACTIVE);
        }

        if (string.IsNullOrWhiteSpace(product.LicenceProductId))
        {
            return Result<LicenceTarget>.FailureCode(HostpanelErrorCodes.LICENCE_PRODUCT_MISSING);
        }

        var account = service.RequireHostingAccount();
        if (account.IsFailure)
        {
            return Result<LicenceTarget>.FailureCode(account.ErrorCode!);
        }

        var server = await _bus.FindServerAsync(service, ct);
        if (server is null)
        {
            return Result<LicenceTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NO_SERVER_ASSIGNED);
        }

        return _router.IsLicence(server)
            ? Result<LicenceTarget>.Success(new LicenceTarget(service.Id, service.ClientId, product.LicenceProductId, account.Value!, server))
            : Result<LicenceTarget>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_LICENCE);
    }
}
