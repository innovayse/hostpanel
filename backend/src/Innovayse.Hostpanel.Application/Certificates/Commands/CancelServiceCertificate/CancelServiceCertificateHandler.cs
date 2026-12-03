using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.CancelServiceCertificate;

/// <summary>Cancels the certificate order of a service for staff, at the authority when it holds one.</summary>
public sealed class CancelServiceCertificateHandler
{
    /// <summary>The reason the authority records.</summary>
    private const string Reason = "Cancelled by staff";

    /// <summary>Finds the certificate of the service.</summary>
    private readonly CertificateTargetResolver _targets;

    /// <summary>Cancels the order.</summary>
    private readonly CertificateRetirement _retirement;

    /// <summary>Writes the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>The module's data context, the unit of work of the activity entry.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes a new instance of <see cref="CancelServiceCertificateHandler"/>.</summary>
    /// <param name="targets">Finds the certificate of the service.</param>
    /// <param name="retirement">Cancels the order.</param>
    /// <param name="activity">Writes the client's activity log.</param>
    /// <param name="context">The module's data context, the unit of work of the activity entry.</param>
    public CancelServiceCertificateHandler(
        CertificateTargetResolver targets, CertificateRetirement retirement, IActivityLogger activity, IHostpanelDbContext context)
    {
        _targets = targets;
        _retirement = retirement;
        _activity = activity;
        _context = context;
    }

    /// <summary>Handles <see cref="CancelServiceCertificateCommand"/>.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The certificate after the cancel, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_CERTIFICATE</c>,
    /// <c>CERTIFICATE_ORDER_STATE_INVALID</c> when it is issued or already ended, a <c>PANEL_*</c> code or
    /// <c>SERVICE_CERTIFICATE_UPSTREAM_FAILED</c>.
    /// </returns>
    public async Task<Result<CertificateDetailsDto>> HandleAsync(CancelServiceCertificateCommand cmd, CancellationToken ct)
    {
        var target = await _targets.ResolveAsync(cmd.ServiceId, requireActive: false, ct);
        if (target.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(target.ErrorCode!);
        }

        var (service, order, server) = target.Value!;
        var cancelled = await _retirement.CancelAsync(order, server, Reason, ct);
        if (cancelled.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(cancelled.ErrorCode!);
        }

        await _activity.RecordAsync(new ActivityLogEntry(service.ClientId, $"Cancelled the certificate order of service #{service.Id}"), ct);
        await _context.SaveChangesAsync(ct);
        return Result<CertificateDetailsDto>.Success(CertificateDetailsDto.From(order, null, forStaff: true, canRevoke: target.Value!.CanRevoke));
    }
}
