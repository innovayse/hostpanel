using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Services.Commands.UnsuspendService;

/// <summary>
/// Re-activates a suspended client service on its panel, then marks it active on the platform.
/// </summary>
/// <remarks>
/// The state is checked before the panel is asked, so a service the transition would refuse never
/// reaches the panel. The panel is asked synchronously and its refusal answered, so the platform's
/// record only changes when the panel agreed; a service with no account or no usable server is still
/// moved, because there is nowhere upstream to tell.
/// </remarks>
public sealed class UnsuspendServiceHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Sends the operation to the panel the account lives on.</summary>
    private readonly IHostedAccountOperations _hostedAccounts;

    /// <summary>Reads the current moment.</summary>
    private readonly IClock _clock;

    /// <summary>Stages the activity log line in the same save as the status change.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="hostedAccounts">Sends the operation to the panel the account lives on.</param>
    /// <param name="clock">Reads the current moment.</param>
    /// <param name="activity">Stages the activity log line in the same save as the status change.</param>
    public UnsuspendServiceHandler(
        IHostpanelDbContext context, IHostedAccountOperations hostedAccounts, IClock clock, IActivityLogger activity)
    {
        _activity = activity;
        _context = context;
        _hostedAccounts = hostedAccounts;
        _clock = clock;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The service to unsuspend.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or <c>SERVICE_NOT_FOUND</c> when the id names no service, <c>SERVICE_NOT_SUSPENDED</c> when
    /// the service is not Suspended, or <c>SERVICE_UNSUSPEND_UPSTREAM_FAILED</c> when the panel refuses.
    /// </returns>
    public async Task<Result> HandleAsync(UnsuspendServiceCommand cmd, CancellationToken ct)
    {
        // Tracked, not AsNoTracking: the service is mutated and saved below.
        var service = await _context.ClientServices.FirstOrDefaultAsync(s => s.Id == cmd.ServiceId, ct);
        if (service is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        if (!service.CanUnsuspend)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_SUSPENDED);
        }

        var outcome = await _hostedAccounts.UnsuspendAsync(
            new HostedAccountUnsuspension(HostedAccountTarget.Of(service)), ct);
        if (outcome is HostedAccountOutcome.Busy)
        {
            // Nothing was sent and nothing is recorded: the service stays as it was for the caller (staff, a cron's next run) to retry.
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING);
        }

        if (outcome is HostedAccountOutcome.Failed)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_UNSUSPEND_UPSTREAM_FAILED);
        }

        // The panel was asked above and its failure answered, so the event that would ask again is skipped.
        var wasSource = service.SuspensionSource;
        service.Unsuspend(_clock.UtcNow, hostingAlreadyUpdated: true);

        // Staged only now, after the panel agreed and the transition was accepted, so a refusal never logs a success.
        await _activity.RecordAsync(
            new ActivityLogEntry(
                service.ClientId,
                $"Unsuspended Service - Service ID: {service.Id} - Was suspended by: {Describe(wasSource)}"),
            ct);

        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>Words who had suspended the service for the activity log.</summary>
    /// <param name="source">The suspension's source, or <see langword="null"/> when none was recorded.</param>
    /// <returns>The cause in the operator's words.</returns>
    private static string Describe(Domain.Services.Enums.SuspensionSource? source) => source switch
    {
        Domain.Services.Enums.SuspensionSource.Overdue => "overdue invoice",
        Domain.Services.Enums.SuspensionSource.DomainExpired => "domain expiry",
        Domain.Services.Enums.SuspensionSource.Other => "client account closed",
        _ => "staff",
    };
}
