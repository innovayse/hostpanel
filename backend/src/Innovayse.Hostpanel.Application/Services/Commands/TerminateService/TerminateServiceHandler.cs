using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;
using Innovayse.Hostpanel.Application.Services.Commands.RemoveTerminatedAccountJail;
using Innovayse.Hostpanel.Shared.Constants;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Services.Commands.TerminateService;

/// <summary>
/// Removes a client service's hosting account from its panel, then marks the service terminated on the platform.
/// </summary>
/// <remarks>
/// The state is checked before the panel is asked, so a service the transition would refuse never
/// reaches the panel. The panel is asked synchronously and its refusal answered, so the platform's
/// record only changes when the panel agreed; a service with no account or no usable server is still
/// moved, because there is nowhere upstream to tell. A virtual server platform that removes the server later answers
/// the date, which is stored on the service: the service is terminated for billing now, and the terminate is never sent again,
/// because the guard above refuses a terminated service before the platform is asked. Once the panel has removed the account, a
/// save that loses a concurrency conflict is applied once more to the service as the other change left it, so the record does
/// not stay Active over a deleted account; if that also fails it is logged as an error for staff to reconcile.
/// </remarks>
public sealed class TerminateServiceHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Sends the operation to the panel the account lives on.</summary>
    private readonly IHostedAccountOperations _hostedAccounts;

    /// <summary>Reads the current moment.</summary>
    private readonly IClock _clock;

    /// <summary>Queues the removal of the deleted account's SSH jail.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Logs a termination the platform could not record after the panel removed the account.</summary>
    private readonly ILogger<TerminateServiceHandler> _logger;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="hostedAccounts">Sends the operation to the panel the account lives on.</param>
    /// <param name="clock">Reads the current moment.</param>
    /// <param name="bus">Queues the removal of the deleted account's SSH jail.</param>
    /// <param name="logger">Logs a termination the platform could not record after the panel removed the account.</param>
    public TerminateServiceHandler(
        IHostpanelDbContext context, IHostedAccountOperations hostedAccounts, IClock clock, IMessageBus bus, ILogger<TerminateServiceHandler> logger)
    {
        _bus = bus;
        _logger = logger;
        _context = context;
        _hostedAccounts = hostedAccounts;
        _clock = clock;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The service to terminate and the reason for the panel.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, or <c>SERVICE_NOT_FOUND</c> when the id names no service, <c>SERVICE_TERMINATE_NOT_ALLOWED</c> when
    /// the service is already terminated, or <c>SERVICE_TERMINATE_UPSTREAM_FAILED</c> when the panel refuses.
    /// </returns>
    public async Task<Result> HandleAsync(TerminateServiceCommand cmd, CancellationToken ct)
    {
        // Tracked, not AsNoTracking: the service is mutated and saved below.
        var service = await _context.ClientServices.FirstOrDefaultAsync(s => s.Id == cmd.ServiceId, ct);
        if (service is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        if (!service.CanTerminate)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_TERMINATE_NOT_ALLOWED);
        }

        var termination = await _hostedAccounts.TerminateAsync(
            new HostedAccountTermination(HostedAccountTarget.Of(service), cmd.Reason), ct);
        var outcome = termination.Outcome;
        if (outcome is HostedAccountOutcome.Busy)
        {
            // Nothing was sent and nothing is recorded: the service stays as it was for the caller (staff, a cron's next run) to retry.
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING);
        }

        if (outcome is HostedAccountOutcome.Failed)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_TERMINATE_UPSTREAM_FAILED);
        }

        // The panel was asked above and its failure answered, so the event that would ask again is skipped.
        service.Terminate(
            _clock.UtcNow, cmd.Reason, hostingAlreadyUpdated: true, platformRemovalScheduledAt: termination.RemovalScheduledAt);

        if (!await TrySaveAsync(ct) && !await ReapplyAsync(service.Id, cmd.Reason, termination.RemovalScheduledAt, ct))
        {
            return Result.FailureCode(SharedErrorCodes.Conflict);
        }

        if (outcome is HostedAccountOutcome.Updated)
        {
            // The panel deleted the account: its SSH jail on the server (kept for re-enrolment) can go too.
            await _bus.PublishAsync(new RemoveTerminatedAccountJailCommand(service.Id));
        }

        return Result.Success();
    }

    /// <summary>Saves the termination, dropping everything tracked when another change of the service was saved first.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when saved; <see langword="false"/> after a lost concurrency conflict.</returns>
    private async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await _context.SaveChangesAsync(ct);
            return true;
        }
        catch (ConcurrencyConflictException)
        {
            _context.DetachAll();
            return false;
        }
    }

    /// <summary>
    /// Applies the termination once more to the service as the winning change left it: the panel already removed the
    /// account, so the record must follow. A service the other change already terminated needs nothing (the race is still
    /// answered as lost); one that still cannot be saved is logged as an error for staff to reconcile.
    /// </summary>
    /// <param name="serviceId">The service whose account the panel removed.</param>
    /// <param name="reason">The reason passed to the panel.</param>
    /// <param name="platformRemovalScheduledAt">When the platform removes the server it kept, or <see langword="null"/>.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when this call recorded the termination.</returns>
    private async Task<bool> ReapplyAsync(
        int serviceId, string? reason, DateTimeOffset? platformRemovalScheduledAt, CancellationToken ct)
    {
        var current = await _context.ClientServices.FirstOrDefaultAsync(s => s.Id == serviceId, ct);
        if (current is { CanTerminate: false })
        {
            // The other change terminated it: the record already matches the panel, and the caller is told it lost the race.
            return false;
        }

        if (current is not null)
        {
            current.Terminate(
                _clock.UtcNow, reason, hostingAlreadyUpdated: true, platformRemovalScheduledAt: platformRemovalScheduledAt);
            if (await TrySaveAsync(ct))
            {
                return true;
            }
        }

        _logger.LogError(
            "Service {ServiceId} was removed from its panel but could not be recorded as terminated; reconcile it by hand.", serviceId);
        return false;
    }
}
