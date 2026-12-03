using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Commands.ProvisionLicence;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RetryPendingLicencesCron;

/// <summary>
/// Handles <see cref="RetryPendingLicencesCronCommand"/>. Every attempt is the idempotent <see cref="ProvisionLicenceCommand"/>, which
/// sends the stored reference, so a retry never buys a licence twice; a vendor that is still down leaves the service Pending for the next run, while a service that failed for a reason only staff can cure is not retried.
/// </summary>
public sealed class RetryPendingLicencesCronHandler
{
    /// <summary>The most services one run retries, so a long outage cannot make one run unbounded.</summary>
    private const int BatchSize = 100;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The bus each retry is sent through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Runs the job under its schedule and records the outcome.</summary>
    private readonly RecurringJobs _jobs;

    /// <summary>Records a retry that did not settle.</summary>
    private readonly ILogger<RetryPendingLicencesCronHandler> _logger;

    /// <summary>Initializes a new instance of the <see cref="RetryPendingLicencesCronHandler"/> class.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">The bus each retry is sent through.</param>
    /// <param name="jobs">Runs the job under its schedule and records the outcome.</param>
    /// <param name="logger">Records a retry that did not settle.</param>
    public RetryPendingLicencesCronHandler(
        IHostpanelDbContext context, IMessageBus bus, RecurringJobs jobs, ILogger<RetryPendingLicencesCronHandler> logger)
    {
        _context = context;
        _bus = bus;
        _jobs = jobs;
        _logger = logger;
    }

    /// <summary>Handles the job.</summary>
    /// <param name="cmd">The job message.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the run is recorded.</returns>
    public Task HandleAsync(RetryPendingLicencesCronCommand cmd, CancellationToken ct)
    {
        _ = cmd;
        return _jobs.RunAsync<RetryPendingLicencesCronCommand>(_jobs.Schedules.RetryPendingLicences, () => RunAsync(ct), ct);
    }

    /// <summary>Retries every pending licence service, oldest first.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when every service was tried.</returns>
    private async Task RunAsync(CancellationToken ct)
    {
        // Only a licence service ever holds a binding, so the column finds them without joining the products. Only a service created by
        // the fulfilment of a paid order line is retried: a licence costs the reseller account money, so one ordered without an order
        // (and so without a paid invoice) is never bought by a background job; staff provision it from the service page.
        // A service whose last attempt failed for a reason a retry cannot cure (ProvisioningFailureCode) is left to staff, whose own
        // provision attempt still tries it and clears the record on success; only unfinished or unanswered attempts are retried here.
        var ids = await _context.ClientServices
            .AsNoTracking()
            .Where(s => s.Status == ServiceStatus.Pending && s.LicenceBinding != null && s.OrderItemId != null
                && s.ProvisioningFailureCode == null)
            .OrderBy(s => s.Id)
            .Select(s => s.Id)
            .Take(BatchSize)
            .ToListAsync(ct);

        var activated = 0;
        foreach (var id in ids)
        {
            try
            {
                var outcome = await _bus.InvokeAsync<Result>(new ProvisionLicenceCommand(id), ct);
                activated += outcome.IsSuccess ? 1 : 0;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One service never stops the others; it stays Pending and the next run tries it again.
                _logger.LogWarning(ex, "Retrying the licence of service {ServiceId} failed.", id);
            }
        }

        _logger.LogInformation("RetryPendingLicencesCron retried {Count} pending licences and activated {Activated}.", ids.Count, activated);
    }
}
