using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Billing.Commands.SettlePendingGatewayRefundsCron;

/// <summary>
/// Scheduled handler that settles the pending gateway refunds through <see cref="PendingGatewayRefundSettler"/>, the
/// least recently checked first. A recurring background message, so it returns <see cref="Task"/>; a pass is idempotent,
/// a refund that fails is logged, stamped as checked and skipped so the others still run, and a later pass retries it. Every
/// pass also tells staff, once per refund, about the refunds still pending after
/// <c>ScheduledJobs:PendingRefundAlertAfterHours</c>.
/// </summary>
public sealed class SettlePendingGatewayRefundsCronHandler
{
    /// <summary>The most refunds one pass asks about, so a pass stays short; the rest wait for the next one.</summary>
    private const int BatchSize = 200;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Asks a plugin about one pending refund and applies the answer.</summary>
    private readonly PendingGatewayRefundSettler _settler;

    /// <summary>Runs the pass under its lease and schedules the next one.</summary>
    private readonly RecurringJobs _jobs;

    /// <summary>Records a refund that could not be settled and the end of each pass.</summary>
    private readonly ILogger<SettlePendingGatewayRefundsCronHandler> _logger;

    /// <summary>The clock the age of a refund is measured by.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="settler">Asks a plugin about one pending refund and applies the answer.</param>
    /// <param name="jobs">Runs the pass under its lease and schedules the next one.</param>
    /// <param name="logger">Records a refund that could not be settled and the end of each pass.</param>
    /// <param name="clock">The clock the age of a refund is measured by.</param>
    public SettlePendingGatewayRefundsCronHandler(
        IHostpanelDbContext context,
        PendingGatewayRefundSettler settler,
        RecurringJobs jobs,
        ILogger<SettlePendingGatewayRefundsCronHandler> logger,
        IClock clock)
    {
        _context = context;
        _settler = settler;
        _jobs = jobs;
        _logger = logger;
        _clock = clock;
    }

    /// <summary>Handles the command: runs one pass through <see cref="RecurringJobs"/>, which schedules the next.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the pass has run and the next one is scheduled.</returns>
    public Task HandleAsync(SettlePendingGatewayRefundsCronCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        return _jobs.RunAsync<SettlePendingGatewayRefundsCronCommand>(
            _jobs.Schedules.SettlePendingGatewayRefunds, () => RunAsync(ct), ct);
    }

    /// <summary>One pass: asks about the least recently checked pending refunds, one by one.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once each refund of the batch was asked about.</returns>
    private async Task RunAsync(CancellationToken ct)
    {
        var ids = await _context.PendingGatewayRefunds
            .AsNoTracking()
            .Where(r => r.Status == PendingGatewayRefundStatus.Pending)
            .OrderBy(r => r.CheckedAt ?? r.CreatedAt)
            .ThenBy(r => r.Id)
            .Take(BatchSize)
            .Select(r => r.Id)
            .ToListAsync(ct);

        var settled = 0;
        var failed = 0;
        foreach (var id in ids)
        {
            try
            {
                var status = await _settler.SettleAsync(id, ct);
                if (status is not null and not PendingGatewayRefundStatus.Pending)
                {
                    settled++;
                }
            }
            catch (Exception ex) when (JobFailure.IsFailure(ex, ct))
            {
                // A failed save stays tracked and would ride along with the next refund's; detaching isolates it.
                _context.DetachAll();
                failed++;
                _logger.LogError(ex, "Settling pending gateway refund {PendingRefundId} failed.", id);
                await NoteFailedCheckAsync(id, ct);
            }
        }

        _logger.LogInformation(
            "Checked {RefundCount} pending gateway refunds: {SettledCount} settled, {FailedCount} failed.",
            ids.Count, settled, failed);

        await AlertOverdueAsync(ct);
    }

    /// <summary>
    /// Stamps the check of a refund whose settling failed, so it moves to the back of the queue instead of starving the
    /// others; a failure to stamp is logged and never stops the pass.
    /// </summary>
    /// <param name="id">The pending refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the check is stamped or the failure logged.</returns>
    private async Task NoteFailedCheckAsync(int id, CancellationToken ct)
    {
        try
        {
            await _settler.NoteFailedCheckAsync(id, ct);
        }
        catch (Exception ex) when (JobFailure.IsFailure(ex, ct))
        {
            _context.DetachAll();
            _logger.LogError(ex, "Stamping the check of pending gateway refund {PendingRefundId} failed.", id);
        }
    }

    /// <summary>
    /// Tells staff, once per refund, about the refunds still waiting for their payout after the configured age. The alert
    /// is saved before staff are told (the event is published after the save), so a failed save repeats it next pass
    /// instead of alerting about an unsaved mark.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the overdue refunds are marked.</returns>
    private async Task AlertOverdueAsync(CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var startedBefore = now - _jobs.Schedules.PendingRefundAlertAfter;
        try
        {
            var overdue = await _context.PendingGatewayRefunds
                .Where(r => r.Status == PendingGatewayRefundStatus.Pending
                    && r.OverdueAlertedAt == null
                    && r.CreatedAt <= startedBefore)
                .OrderBy(r => r.CreatedAt)
                .ThenBy(r => r.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            var alerted = overdue.Count(r => r.AlertOverdue(now));
            if (alerted == 0)
            {
                return;
            }

            await _context.SaveChangesAsync(ct);
            _logger.LogWarning(
                "{RefundCount} gateway refunds have been pending for more than {Hours} hours; staff were told.",
                alerted, _jobs.Schedules.PendingRefundAlertAfterHours);
        }
        catch (Exception ex) when (JobFailure.IsFailure(ex, ct))
        {
            _context.DetachAll();
            _logger.LogError(ex, "Marking the overdue pending gateway refunds failed; the next pass retries.");
        }
    }
}
