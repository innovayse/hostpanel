using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Common;

namespace Innovayse.Hostpanel.Application.Billing.Commands.DispatchAccountingEventsCron;

/// <summary>
/// Handles <see cref="DispatchAccountingEventsCronCommand"/>: runs one pass of the accounting sync dispatch under the job
/// lease, then schedules itself from the end of the pass. The pass is bounded by the batch size and by the time each plugin
/// has to answer, so the handler timeout never cuts a delivery short.
/// </summary>
public sealed class DispatchAccountingEventsCronHandler
{
    /// <summary>Delivers the due records.</summary>
    private readonly AccountingEventDispatcher _dispatcher;

    /// <summary>Runs the passes under their lease and schedules the next run.</summary>
    private readonly RecurringJobs _jobs;

    /// <summary>Initializes the handler.</summary>
    /// <param name="dispatcher">Delivers the due records.</param>
    /// <param name="jobs">Runs the passes under their lease and schedules the next run.</param>
    public DispatchAccountingEventsCronHandler(AccountingEventDispatcher dispatcher, RecurringJobs jobs)
    {
        _dispatcher = dispatcher;
        _jobs = jobs;
    }

    /// <summary>Handles the cron command.</summary>
    /// <param name="cmd">The cron command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the pass ended and the next run is scheduled.</returns>
    public Task HandleAsync(DispatchAccountingEventsCronCommand cmd, CancellationToken ct)
    {
        _ = cmd;

        return _jobs.RunAsync<DispatchAccountingEventsCronCommand>(
            _jobs.Schedules.DispatchAccountingEvents, () => _dispatcher.RunAsync(ct), ct);
    }
}
