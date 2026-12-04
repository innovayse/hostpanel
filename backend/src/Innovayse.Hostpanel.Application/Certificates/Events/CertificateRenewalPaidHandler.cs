using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Certificates.Events;

/// <summary>
/// Handles <see cref="ServiceRenewalAppliedEvent"/> for a certificate service: the client paid the next period, so the certificate
/// is renewed at the authority through <see cref="CertificateOrderProcessor"/>, the same idempotent path staff renewals take. A
/// service without a certificate is left to the other handlers. Delivered asynchronously.
/// </summary>
/// <remarks>
/// <para>
/// The renewal is a new order under a new reference, linked to the issued one, and the reference is saved before the authority is
/// called, so a lost answer is found again by the background job instead of being bought twice. The paid invoice line is
/// recorded on the certificate with its renewal, so each paid line renews once and a repeated event changes nothing.
/// </para>
/// <para>
/// A renewal paid while the certificate is being reissued is never dropped: it is marked due on the certificate, and the
/// background job starts it once the reissue resolves to an issued or expired certificate.
/// </para>
/// <para>
/// When the stored CSR no longer passes the host's checks, or the authority refuses the renewal's request, the renewal goes back
/// to the client: the certificate awaits a new CSR, linked to the issued order, and the client's submission is placed as the
/// renewal. The issued certificate stays downloadable meanwhile.
/// </para>
/// </remarks>
public sealed class CertificateRenewalPaidHandler
{
    /// <summary>Finds the certificate of the service and its authority account.</summary>
    private readonly CertificateTargetResolver _targets;

    /// <summary>Places the renewal.</summary>
    private readonly CertificateOrderProcessor _processor;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Writes the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Logs what was skipped or failed, by ids and codes only.</summary>
    private readonly ILogger<CertificateRenewalPaidHandler> _logger;

    /// <summary>Initializes the handler.</summary>
    /// <param name="targets">Finds the certificate of the service and its authority account.</param>
    /// <param name="processor">Places the renewal.</param>
    /// <param name="context">The module's data context.</param>
    /// <param name="activity">Writes the client's activity log.</param>
    /// <param name="logger">Logs what was skipped or failed, by ids and codes only.</param>
    public CertificateRenewalPaidHandler(
        CertificateTargetResolver targets,
        CertificateOrderProcessor processor,
        IHostpanelDbContext context,
        IActivityLogger activity,
        ILogger<CertificateRenewalPaidHandler> logger)
    {
        _targets = targets;
        _processor = processor;
        _context = context;
        _activity = activity;
        _logger = logger;
    }

    /// <summary>How many times a renewal is tried again when another attempt changed the certificate first.</summary>
    private const int MaxAttempts = 3;

    /// <summary>Renews the certificate of a service whose renewal invoice was paid.</summary>
    /// <param name="evt">The applied renewal.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the message has been handled.</returns>
    public async Task HandleAsync(ServiceRenewalAppliedEvent evt, CancellationToken ct)
    {
        // A reissue, a client's submission or the background job may change the certificate between the read and the save. The
        // paid line is recorded with the renewal, so reading the certificate again and retrying never renews twice.
        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            if (await TryHandleAsync(evt, ct))
            {
                return;
            }

            _context.DetachAll();
        }

        _logger.LogError(
            "The paid renewal of certificate service {ServiceId} (invoice line {InvoiceItemId}) kept conflicting with other changes; it was not recorded.",
            evt.ServiceId, evt.InvoiceItemId);
        throw new InvalidOperationException($"The paid renewal of certificate service {evt.ServiceId} could not be recorded.");
    }

    /// <summary>One attempt at handling the paid renewal.</summary>
    /// <param name="evt">The applied renewal.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="false"/> when another attempt changed the certificate first, so the renewal is tried again.</returns>
    private async Task<bool> TryHandleAsync(ServiceRenewalAppliedEvent evt, CancellationToken ct)
    {
        var target = await _targets.ResolveAsync(evt.ServiceId, requireActive: false, ct);
        if (target.IsFailure)
        {
            // Most services are not certificates; only an account that went missing is worth a line for staff.
            if (target.ErrorCode is not (HostpanelErrorCodes.SERVICE_NOT_CERTIFICATE or HostpanelErrorCodes.SERVICE_NOT_FOUND))
            {
                _logger.LogWarning("The paid renewal of certificate service {ServiceId} was not started: {ErrorCode}.", evt.ServiceId, target.ErrorCode);
            }

            return true;
        }

        var (service, order, server) = target.Value!;
        if (service.Status is ServiceStatus.Terminated || order.HasRenewalFor(evt.InvoiceItemId))
        {
            // Ended, or this paid line's renewal is already started or due: a repeated event must not buy again.
            return true;
        }

        if (order.Status is CertificateOrderStatus.Reissuing)
        {
            // Not renewable while the reissue runs: kept due on the certificate, and the background job starts it once the
            // reissue resolves to an issued or expired certificate.
            if (!order.MarkRenewalDue(evt.InvoiceItemId))
            {
                _logger.LogWarning(
                    "The paid renewal of certificate service {ServiceId} (invoice line {InvoiceItemId}) joins a renewal already due.",
                    evt.ServiceId, evt.InvoiceItemId);
                return true;
            }

            await _activity.RecordAsync(
                new ActivityLogEntry(service.ClientId, $"The paid certificate renewal of service #{service.Id} (invoice #{evt.InvoiceId}) waits for the running reissue"), ct);
            try
            {
                await _context.SaveChangesAsync(ct);
                return true;
            }
            catch (ConcurrencyConflictException)
            {
                return false;
            }
        }

        if (order.Status is not (CertificateOrderStatus.Issued or CertificateOrderStatus.Expired))
        {
            // Still being ordered, already renewing, or ended: nothing to renew now.
            _logger.LogInformation(
                "The paid renewal of certificate service {ServiceId} was not started: the certificate is {Status}.", evt.ServiceId, order.Status);
            return true;
        }

        // The processor saves the renewal and its paid line with the claim before the authority is called: the new reference
        // survives a lost answer, and a repeated event or the background job cannot renew it a second time. A refused renewal is
        // handed back to the client by the order itself: it waits for a corrected CSR, linked to the order it renews.
        var started = await _processor.StartPaidRenewalAsync(order, service.ClientId, server, evt.InvoiceItemId, ct);
        if (started.ErrorCode == HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID)
        {
            // Another attempt changed the certificate first (a reissue may have started): read it again.
            return false;
        }

        if (started.IsFailure)
        {
            _logger.LogWarning("The paid certificate renewal of service {ServiceId} was not placed: {ErrorCode}.", order.ServiceId, started.ErrorCode);
        }

        return true;
    }
}
