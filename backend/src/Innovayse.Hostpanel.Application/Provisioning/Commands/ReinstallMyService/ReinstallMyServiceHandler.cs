using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Application.Provisioning.Commands.ReinstallService;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ReinstallMyService;

/// <summary>
/// Lets a client reinstall the account of a service they own, only when the service's product allows a client to
/// (<c>ClientMayReinstall</c>): a reinstall wipes the account's data, so the operator opts a product in. The reinstall itself is
/// the staff command's, so both paths reach the panel the same way, and it refuses a service that is not Active. A
/// <see cref="ServiceWipeGuard"/> keeps a double click or a second tab from starting a second reinstall while one runs or just after.
/// </summary>
public sealed class ReinstallMyServiceHandler
{
    /// <summary>Checks that the caller owns the service.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>The database context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the product and runs the reinstall.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Records the reinstall in the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Keeps a second wipe of the service from starting while one runs or just after.</summary>
    private readonly ServiceWipeGuard _wipes;

    /// <summary>Initializes a new instance of the <see cref="ReinstallMyServiceHandler"/> class.</summary>
    /// <param name="ownership">Checks that the caller owns the service.</param>
    /// <param name="context">The database context.</param>
    /// <param name="bus">Reads the product and runs the reinstall.</param>
    /// <param name="activity">Records the reinstall in the client's activity log.</param>
    /// <param name="wipes">Keeps a second wipe of the service from starting while one runs or just after.</param>
    public ReinstallMyServiceHandler(
        IServiceOwnership ownership, IHostpanelDbContext context, IMessageBus bus, IActivityLogger activity, ServiceWipeGuard wipes)
    {
        _ownership = ownership;
        _context = context;
        _bus = bus;
        _activity = activity;
        _wipes = wipes;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The service to reinstall.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success; <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; <c>SERVICE_REINSTALL_FORBIDDEN</c> when its product
    /// does not let a client reinstall; <c>SERVICE_NOT_ACTIVE</c> when the service is not Active; <c>SERVICE_WIPE_ALREADY_RUNNING</c>
    /// when a reinstall or rebuild of it runs or has just finished; otherwise what <see cref="ReinstallServiceHandler"/> answers.
    /// </returns>
    public async Task<Result> HandleAsync(ReinstallMyServiceCommand cmd, CancellationToken ct)
    {
        var ownership = await _ownership.RequireOwnedByCallerAsync(cmd.ServiceId, ct);
        if (ownership.IsFailure)
        {
            return ownership;
        }

        var service = await _context.ClientServices.AsNoTracking()
            .Where(s => s.Id == cmd.ServiceId)
            .Select(s => new { s.ClientId, s.ProductId, s.Status })
            .FirstOrDefaultAsync(ct);
        if (service is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        var products = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(new GetProductsByIdsQuery([service.ProductId]), ct);
        if (products.Value?.FirstOrDefault() is not { ClientMayReinstall: true })
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_REINSTALL_FORBIDDEN);
        }

        // Refused here as well as in the staff command, so a suspended or unpaid service never takes the wipe guard.
        if (service.Status is not ServiceStatus.Active)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_ACTIVE);
        }

        var reinstalled = await _wipes.RunAsync(
            cmd.ServiceId,
            () => _bus.InvokeAsync<Result>(new ReinstallServiceCommand(cmd.ServiceId), ct),
            Result.FailureCode(HostpanelErrorCodes.SERVICE_WIPE_ALREADY_RUNNING),
            ct);
        if (reinstalled.IsSuccess)
        {
            await _activity.RecordAsync(new ActivityLogEntry(service.ClientId, $"Reinstalled service #{cmd.ServiceId}"), ct);
            await _context.SaveChangesAsync(ct);
        }

        return reinstalled;
    }
}
