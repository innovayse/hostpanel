using Innovayse.Hostpanel.Application.Certificates.Commands.PollCertificateOrdersCron;
using Innovayse.Hostpanel.Application.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Innovayse.Hostpanel.Infrastructure.Scheduling;

/// <summary>Starts the recurring pass over the certificate orders the authorities still work on.</summary>
public sealed class CertificateScheduledJobsStartup : IHostedService
{
    /// <summary>Creates the scope the recurring jobs service is resolved in.</summary>
    private readonly IServiceScopeFactory _scopeFactory;

    /// <summary>Initializes a new instance of the <see cref="CertificateScheduledJobsStartup"/> class.</summary>
    /// <param name="scopeFactory">Creates the scope the recurring jobs service is resolved in.</param>
    public CertificateScheduledJobsStartup(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    /// <summary>Schedules the first run.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when it is scheduled.</returns>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetRequiredService<RecurringJobs>();

        await jobs.StartAsync<PollCertificateOrdersCronCommand>(jobs.Schedules.PollCertificateOrders, cancellationToken);
    }

    /// <summary>Nothing to stop: the next run is a scheduled message.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A completed task.</returns>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
