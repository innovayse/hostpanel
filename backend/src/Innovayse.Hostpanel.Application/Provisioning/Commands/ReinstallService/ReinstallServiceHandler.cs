using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ReinstallService;

/// <summary>
/// Reinstalls the account of a service through the provider of its server. The panel keeps the account and its reference, so
/// nothing is stored on the service; a panel that cannot reinstall answers <c>PANEL_OPERATION_NOT_SUPPORTED</c>. Only an Active
/// service is reinstalled: a suspended, unpaid or ended one is unsuspended or renewed first, never wiped and set up afresh.
/// </summary>
public sealed class ReinstallServiceHandler
{
    /// <summary>The database context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Finds the server of the service.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Builds the provider of the server.</summary>
    private readonly IProvisioningProviderFactory _providerFactory;

    /// <summary>Records a failed call.</summary>
    private readonly ILogger<ReinstallServiceHandler> _logger;

    /// <summary>Keeps a second lifecycle call of the same service from running while one is in flight.</summary>
    private readonly ServiceLifecycleGuard _lifecycle;

    /// <summary>Initializes a new instance of the <see cref="ReinstallServiceHandler"/> class.</summary>
    /// <param name="context">The database context.</param>
    /// <param name="bus">Finds the server of the service.</param>
    /// <param name="providerFactory">Builds the provider of the server.</param>
    /// <param name="logger">Records a failed call.</param>
    /// <param name="lifecycle">Keeps a second lifecycle call of the same service from running while one is in flight.</param>
    public ReinstallServiceHandler(
        IHostpanelDbContext context,
        IMessageBus bus,
        IProvisioningProviderFactory providerFactory,
        ILogger<ReinstallServiceHandler> logger,
        ServiceLifecycleGuard lifecycle)
    {
        _context = context;
        _bus = bus;
        _providerFactory = providerFactory;
        _logger = logger;
        _lifecycle = lifecycle;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The service to reinstall.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_PROVISIONED</c>, <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c>,
    /// <c>SERVICE_NO_SERVER_ASSIGNED</c>, the panel's own refusal code (<c>PANEL_OPERATION_NOT_SUPPORTED</c> among them), or
    /// <c>SERVICE_REINSTALL_UPSTREAM_FAILED</c> when the provider fails, or <c>SERVICE_LIFECYCLE_ALREADY_RUNNING</c> when another
    /// lifecycle call of the service is in flight (nothing is sent).
    /// </returns>
    public Task<Result> HandleAsync(ReinstallServiceCommand cmd, CancellationToken ct)
    {
        return _lifecycle.RunAsync(
            cmd.ServiceId,
            () => ReinstallAsync(cmd, ct),
            Result.FailureCode(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING),
            ct);
    }

    /// <summary>Reinstalls the account under the lifecycle guard; see <see cref="HandleAsync"/> for the outcomes.</summary>
    /// <param name="cmd">The service to reinstall.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    private async Task<Result> ReinstallAsync(ReinstallServiceCommand cmd, CancellationToken ct)
    {
        var service = await _context.ClientServices.AsNoTracking().FirstOrDefaultAsync(s => s.Id == cmd.ServiceId, ct);
        if (service is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        if (service.Status is not ServiceStatus.Active)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_ACTIVE);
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

        return await PanelCall.RunAsync(
            () => _providerFactory.CreateFor(server).ReinstallAsync(new ReinstallAccountOrder(service.Id, account.Value!), ct),
            _logger, "Reinstalling", service.Id, server.Id, ct, HostpanelErrorCodes.SERVICE_REINSTALL_UPSTREAM_FAILED);
    }
}
