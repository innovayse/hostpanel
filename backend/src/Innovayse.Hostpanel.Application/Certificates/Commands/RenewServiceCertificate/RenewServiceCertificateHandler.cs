using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.RenewServiceCertificate;

/// <summary>
/// Renews the certificate of an active service for staff. The new reference is saved before the authority is called, so a retry
/// after a lost answer finds the renewal instead of buying a second one.
/// </summary>
public sealed class RenewServiceCertificateHandler
{
    /// <summary>Finds the certificate of the service.</summary>
    private readonly CertificateTargetResolver _targets;

    /// <summary>Places the renewal.</summary>
    private readonly CertificateOrderProcessor _processor;

    /// <summary>Writes the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>The clock the renewal is dated by.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes a new instance of <see cref="RenewServiceCertificateHandler"/>.</summary>
    /// <param name="targets">Finds the certificate of the service.</param>
    /// <param name="processor">Places the renewal.</param>
    /// <param name="activity">Writes the client's activity log.</param>
    /// <param name="clock">The clock the renewal is dated by.</param>
    public RenewServiceCertificateHandler(
        CertificateTargetResolver targets, CertificateOrderProcessor processor, IActivityLogger activity, IClock clock)
    {
        _targets = targets;
        _processor = processor;
        _activity = activity;
        _clock = clock;
    }

    /// <summary>Handles <see cref="RenewServiceCertificateCommand"/>.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The certificate after the renewal was sent, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_ACTIVE</c>,
    /// <c>SERVICE_NOT_CERTIFICATE</c>, <c>CERTIFICATE_ORDER_STATE_INVALID</c> when it is neither issued nor expired, or the
    /// authority's refusal (<c>PANEL_*</c>).
    /// </returns>
    public async Task<Result<CertificateDetailsDto>> HandleAsync(RenewServiceCertificateCommand cmd, CancellationToken ct)
    {
        var target = await _targets.ResolveAsync(cmd.ServiceId, requireActive: true, ct);
        if (target.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(target.ErrorCode!);
        }

        var (service, order, server) = target.Value!;
        if (order.Status is not (CertificateOrderStatus.Issued or CertificateOrderStatus.Expired) || order.CsrPem is null)
        {
            return Result<CertificateDetailsDto>.FailureCode(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
        }

        order.BeginRenewal(_clock.UtcNow);
        await _activity.RecordAsync(new ActivityLogEntry(service.ClientId, $"Renewed the certificate of service #{service.Id}"), ct);

        // The processor saves the renewal with its claim before the authority is called: the new reference survives a lost answer,
        // and a concurrent renewal or the background job cannot renew it a second time.
        var placed = await _processor.PlaceAsync(order, service.ClientId, server, ct);
        return placed.IsFailure
            ? Result<CertificateDetailsDto>.FailureCode(placed.ErrorCode!)
            : Result<CertificateDetailsDto>.Success(CertificateDetailsDto.From(order, null, forStaff: true, canRevoke: target.Value!.CanRevoke));
    }
}
