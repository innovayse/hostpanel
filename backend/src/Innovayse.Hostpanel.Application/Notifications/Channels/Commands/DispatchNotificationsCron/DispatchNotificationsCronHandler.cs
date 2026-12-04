using Innovayse.Hostpanel.Application.Common;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.DispatchNotificationsCron;

/// <summary>Handles <see cref="DispatchNotificationsCronCommand"/>: one pass of <see cref="NotificationDispatcher"/> under the job's lease.</summary>
public sealed class DispatchNotificationsCronHandler
{
    /// <summary>The pass.</summary>
    private readonly NotificationDispatcher _dispatcher;

    /// <summary>Runs the pass under the job's lease and schedules the next one.</summary>
    private readonly RecurringJobs _jobs;

    /// <summary>Initializes a new instance of the <see cref="DispatchNotificationsCronHandler"/> class.</summary>
    /// <param name="dispatcher">The pass.</param>
    /// <param name="jobs">Runs the pass under the job's lease.</param>
    public DispatchNotificationsCronHandler(NotificationDispatcher dispatcher, RecurringJobs jobs)
    {
        _dispatcher = dispatcher;
        _jobs = jobs;
    }

    /// <summary>Runs one pass.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the pass ended.</returns>
    public Task HandleAsync(DispatchNotificationsCronCommand cmd, CancellationToken ct)
    {
        _ = cmd;
        return _jobs.RunAsync<DispatchNotificationsCronCommand>(
            _jobs.Schedules.DispatchNotifications, () => _dispatcher.RunAsync(ct), ct);
    }
}
