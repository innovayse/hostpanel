using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ChangePackage;

/// <summary>
/// Changes the hosting package of a provisioned account by calling the provisioning provider.
/// </summary>
public sealed class ChangePackageHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the service's server from the Admin module.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Sends the change to the panel or the virtual server platform of the service's server.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Logs a provider failure without putting its detail on the wire.</summary>
    private readonly ILogger<ChangePackageHandler> _logger;

    /// <summary>Keeps a second lifecycle call of the same service from running while one is in flight.</summary>
    private readonly ServiceLifecycleGuard _lifecycle;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">Reads the service's server from the Admin module.</param>
    /// <param name="router">Sends the change to the panel or the virtual server platform of the service's server.</param>
    /// <param name="logger">Logs a provider failure without putting its detail on the wire.</param>
    /// <param name="lifecycle">Keeps a second lifecycle call of the same service from running while one is in flight.</param>
    public ChangePackageHandler(
        IHostpanelDbContext context,
        IMessageBus bus,
        ServiceProvisioningRouter router,
        ILogger<ChangePackageHandler> logger,
        ServiceLifecycleGuard lifecycle)
    {
        _context = context;
        _bus = bus;
        _router = router;
        _logger = logger;
        _lifecycle = lifecycle;
    }

    /// <summary>
    /// Handles the command.
    /// </summary>
    /// <param name="cmd">The service to reassign and the hosting package to give it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or <c>SERVICE_NOT_FOUND</c> when the id names no service,
    /// <c>SERVICE_NOT_PROVISIONED</c> when the service has never been provisioned,
    /// <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> when the service is terminated and its account removed,
    /// <c>SERVICE_NO_SERVER_ASSIGNED</c> when it has no usable server,
    /// <c>SERVICE_LIFECYCLE_ALREADY_RUNNING</c> when another lifecycle call of the service is in flight (nothing is sent), or
    /// the panel's own refusal code (<see cref="PanelErrorCodes"/>) when a panel plugin refuses with a reason, or
    /// <c>SERVICE_PACKAGE_UPSTREAM_FAILED</c> when the provider rejects the change.
    /// </returns>
    public Task<Result> HandleAsync(ChangePackageCommand cmd, CancellationToken ct)
    {
        return _lifecycle.RunAsync(
            cmd.ServiceId,
            () => ChangeAsync(cmd, ct),
            Result.FailureCode(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING),
            ct);
    }

    /// <summary>Changes the package under the lifecycle guard; see <see cref="HandleAsync"/> for the outcomes.</summary>
    /// <param name="cmd">The service to reassign and the hosting package to give it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    private async Task<Result> ChangeAsync(ChangePackageCommand cmd, CancellationToken ct)
    {
        var service = await _context.ClientServices.FirstOrDefaultAsync(s => s.Id == cmd.ServiceId, ct);
        if (service is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        var account = service.RequireHostingAccount();
        if (account.IsFailure)
        {
            return Result.FailureCode(account.ErrorCode!);
        }

        var server = await _bus.FindServerAsync(service, ct);
        if (server is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NO_SERVER_ASSIGNED);
        }

        // The options belong to the product the package comes from, which is not the service's own while a plan change is applied.
        var products = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(
            new GetProductsByIdsQuery([cmd.TargetProductId ?? service.ProductId]), ct);
        var order = new ChangeAccountPackageOrder(service.Id, account.Value!, cmd.NewPackage)
        {
            ProductOptions = products.Value?.FirstOrDefault()?.ToOrderOptions(),
        };

        return await PanelCall.RunAsync(
            () => _router.ChangePackageAsync(server, order, ct),
            _logger, "Changing package", service.Id, server.Id, ct, HostpanelErrorCodes.SERVICE_PACKAGE_UPSTREAM_FAILED);
    }
}
