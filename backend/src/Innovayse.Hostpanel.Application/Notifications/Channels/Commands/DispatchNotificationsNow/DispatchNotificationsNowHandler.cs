using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Notifications.Channels.Commands.DispatchNotificationsCron;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.DispatchNotificationsNow;

/// <summary>Handles <see cref="DispatchNotificationsNowCommand"/>: one pass, under the scheduled job's lease.</summary>
public sealed class DispatchNotificationsNowHandler
{
    /// <summary>The pass.</summary>
    private readonly NotificationDispatcher _dispatcher;

    /// <summary>Runs the pass once under the job's lease.</summary>
    private readonly RecurringJobs _jobs;

    /// <summary>Initializes a new instance of the <see cref="DispatchNotificationsNowHandler"/> class.</summary>
    /// <param name="dispatcher">The pass.</param>
    /// <param name="jobs">Runs the pass once under the job's lease.</param>
    public DispatchNotificationsNowHandler(NotificationDispatcher dispatcher, RecurringJobs jobs)
    {
        _dispatcher = dispatcher;
        _jobs = jobs;
    }

    /// <summary>Runs one pass, unless the scheduled one is running.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the pass ended.</returns>
    public Task HandleAsync(DispatchNotificationsNowCommand cmd, CancellationToken ct)
    {
        _ = cmd;

        // Named by the scheduled chain's command: one job, one lease, whichever message starts the pass.
        return _jobs.RunOnceAsync<DispatchNotificationsCronCommand>(
            _jobs.Schedules.DispatchNotifications, () => _dispatcher.RunAsync(ct), ct);
    }
}
