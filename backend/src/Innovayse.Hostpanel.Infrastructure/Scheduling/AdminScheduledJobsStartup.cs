using Innovayse.Hostpanel.Application.Admin.Commands.CheckReleaseUpdatesCron;
using Innovayse.Hostpanel.Application.Admin.Plugins.Commands.EnrollRegistryInstanceCron;
using Innovayse.Hostpanel.Application.Admin.Plugins.Commands.SweepExpiredPluginDataCron;
using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Notifications.Channels.Commands.DispatchNotificationsCron;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Innovayse.Hostpanel.Infrastructure.Scheduling;

/// <summary>
/// Hosted service that starts the admin background jobs on application startup. Currently
/// manages the daily GitHub release-update check, the enrolment of this installation with the plugin registry and the sweep of expired plugin store values. The hour and
/// the interval are taken from <c>ScheduledJobsOptions</c>, which the job handlers read too, so each schedule is stated once.
/// </summary>
/// <remarks>
/// <see cref="RecurringJobs.StartAsync{TCommand}"/> schedules the job for its next regular run, or
/// right now when the job missed its last one (the application was down or restarting during the
/// run hour). The handler schedules every later run itself.
/// </remarks>
public sealed class AdminScheduledJobsStartup : IHostedService
{
    /// <summary>Opens the scope each startup run resolves its services in.</summary>
    private readonly IServiceScopeFactory _scopeFactory;

    /// <summary>Initializes a new instance of the <see cref="AdminScheduledJobsStartup"/> class.</summary>
    /// <param name="scopeFactory">Opens the scope each startup run resolves its services in.</param>
    public AdminScheduledJobsStartup(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    /// <summary>Starts every admin background job.</summary>
    /// <param name="cancellationToken">Cancellation token provided by the host.</param>
    /// <returns>A <see cref="Task"/> that completes once the first run of every job is scheduled.</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetRequiredService<RecurringJobs>();
        var schedules = jobs.Schedules;

        await jobs.StartAsync<CheckReleaseUpdatesCronCommand>(schedules.CheckReleaseUpdates, cancellationToken);
        await jobs.StartAsync<EnrollRegistryInstanceCronCommand>(schedules.EnrollRegistryInstance, cancellationToken);
        await jobs.StartAsync<SweepExpiredPluginDataCronCommand>(schedules.SweepExpiredPluginData, cancellationToken);
        await jobs.StartAsync<DispatchNotificationsCronCommand>(schedules.DispatchNotifications, cancellationToken);
    }

    /// <summary>
    /// No-op: nothing needs cleanup on shutdown. A run scheduled in memory is lost with the
    /// process, and the next start catches the job up from its last recorded success.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token provided by the host.</param>
    /// <returns>A completed <see cref="Task"/>.</returns>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
