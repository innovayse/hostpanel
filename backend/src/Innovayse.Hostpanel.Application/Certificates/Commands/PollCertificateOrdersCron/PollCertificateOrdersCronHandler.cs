using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Application.Services.Extensions;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.PollCertificateOrdersCron;

/// <summary>
/// Handles <see cref="PollCertificateOrdersCronCommand"/>: for every certificate whose next check is due, places an order that is
/// still submitting (under its saved reference, so nothing is bought twice), asks the authority where a placed order stands,
/// stores a certificate once it is issued, and marks an issued certificate past its validity as expired. One order that fails
/// never stops the pass; it is asked again at its next check. Re-schedules itself at the configured interval.
/// </summary>
public sealed class PollCertificateOrdersCronHandler
{
    /// <summary>
    /// The statuses the pass looks at: the ones the authority still works on, an issued one for its expiry, a reissue whose
    /// answer was lost, and an issued or expired one whose paid renewal waited for a reissue (an expired certificate has a next
    /// check only then).
    /// </summary>
    private static readonly CertificateOrderStatus[] DueStatuses =
    [
        CertificateOrderStatus.Submitting,
        CertificateOrderStatus.Pending,
        CertificateOrderStatus.Validating,
        CertificateOrderStatus.Issued,
        CertificateOrderStatus.Expired,
        CertificateOrderStatus.Reissuing,
    ];

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Places and refreshes one order.</summary>
    private readonly CertificateOrderProcessor _processor;

    /// <summary>Reads the server of an order.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Tells whether a server is an authority account.</summary>
    private readonly ICertificateGatewayFactory _gateways;

    /// <summary>Runs the passes under their lease and schedules the next run.</summary>
    private readonly RecurringJobs _jobs;

    /// <summary>The clock the due moment is read from.</summary>
    private readonly IClock _clock;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<PollCertificateOrdersCronHandler> _logger;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="processor">Places and refreshes one order.</param>
    /// <param name="bus">Reads the server of an order.</param>
    /// <param name="gateways">Tells whether a server is an authority account.</param>
    /// <param name="jobs">Runs the passes under their lease and schedules the next run.</param>
    /// <param name="clock">The clock the due moment is read from.</param>
    /// <param name="logger">Structured logger.</param>
    public PollCertificateOrdersCronHandler(
        IHostpanelDbContext context,
        CertificateOrderProcessor processor,
        IMessageBus bus,
        ICertificateGatewayFactory gateways,
        RecurringJobs jobs,
        IClock clock,
        ILogger<PollCertificateOrdersCronHandler> logger)
    {
        _context = context;
        _processor = processor;
        _bus = bus;
        _gateways = gateways;
        _jobs = jobs;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Brings the due certificate orders up to date, then re-schedules itself.</summary>
    /// <param name="cmd">The scheduled command (marker, no payload).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the message has been handled.</returns>
    public Task HandleAsync(PollCertificateOrdersCronCommand cmd, CancellationToken ct)
    {
        _ = cmd;

        return _jobs.RunAsync<PollCertificateOrdersCronCommand>(_jobs.Schedules.PollCertificateOrders, () => RunAsync(ct), ct);
    }

    /// <summary>One pass of the job.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task.</returns>
    private async Task RunAsync(CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var handled = 0;
        var failed = 0;
        var lastId = 0;
        while (true)
        {
            // Tracked: each order is changed and saved by the processor. Keyset batches, so an order that fails is not read
            // again in this pass.
            var orders = await _context.CertificateOrders
                .Where(o => o.Id > lastId && DueStatuses.Contains(o.Status) && o.NextCheckAt != null && o.NextCheckAt <= now)
                .OrderBy(o => o.Id)
                .Take(JobBatch.Size)
                .ToListAsync(ct);
            if (orders.Count == 0)
            {
                break;
            }

            foreach (var order in orders)
            {
                // The service belongs to the Services module, so its owner is asked through its query.
                var service = await _bus.FindServiceBriefAsync(order.ServiceId, ct);
                if (service is null)
                {
                    _logger.LogWarning("The certificate of service {ServiceId} names no service; it is skipped.", order.ServiceId);
                    failed++;
                    continue;
                }

                var server = await _bus.FindServerAsync(order.ServerId, ct);
                if (server is null || !_gateways.IsCertificateServer(server))
                {
                    _logger.LogWarning("The certificate of service {ServiceId} has no usable authority account; it is skipped.", order.ServiceId);
                    failed++;
                    continue;
                }

                Result outcome;
                try
                {
                    outcome = await _processor.RefreshAsync(order, service.ClientId, server, ct);
                }
                catch (ConcurrencyConflictException)
                {
                    // A client's submission, reissue or renewal changed the certificate since this batch read it: that attempt
                    // owns it now. Detached so the next order's save does not carry the stale change again.
                    _context.Detach(order);
                    outcome = Result.FailureCode(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
                }

                if (outcome.IsSuccess)
                {
                    handled++;
                }
                else
                {
                    failed++;
                }
            }

            lastId = orders[^1].Id;
            _context.DetachAll();
        }

        _logger.LogInformation("PollCertificateOrdersCron brought {HandledCount} certificate orders up to date; {FailedCount} failed.", handled, failed);
    }
}
