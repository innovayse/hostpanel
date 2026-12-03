using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.RevokeServiceCertificate;

/// <summary>Revokes the issued certificate of a service for staff. Irreversible.</summary>
public sealed class RevokeServiceCertificateHandler
{
    /// <summary>The reason the authority records.</summary>
    private const string Reason = "Revoked by staff";

    /// <summary>Finds the certificate of the service.</summary>
    private readonly CertificateTargetResolver _targets;

    /// <summary>Revokes the certificate.</summary>
    private readonly CertificateRetirement _retirement;

    /// <summary>Writes the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>The module's data context, the unit of work of the activity entry.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes a new instance of <see cref="RevokeServiceCertificateHandler"/>.</summary>
    /// <param name="targets">Finds the certificate of the service.</param>
    /// <param name="retirement">Revokes the certificate.</param>
    /// <param name="activity">Writes the client's activity log.</param>
    /// <param name="context">The module's data context, the unit of work of the activity entry.</param>
    public RevokeServiceCertificateHandler(
        CertificateTargetResolver targets, CertificateRetirement retirement, IActivityLogger activity, IHostpanelDbContext context)
    {
        _targets = targets;
        _retirement = retirement;
        _activity = activity;
        _context = context;
    }

    /// <summary>Handles <see cref="RevokeServiceCertificateCommand"/>.</summary>
    /// <param name="cmd">The command; the validator has made sure it is confirmed.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The certificate after the revocation, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_CERTIFICATE</c>,
    /// <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the authority's plugin does not declare revoke,
    /// <c>CERTIFICATE_ORDER_STATE_INVALID</c> when it is not issued, a <c>PANEL_*</c> code or <c>SERVICE_CERTIFICATE_UPSTREAM_FAILED</c>.
    /// </returns>
    public async Task<Result<CertificateDetailsDto>> HandleAsync(RevokeServiceCertificateCommand cmd, CancellationToken ct)
    {
        var target = await _targets.ResolveAsync(cmd.ServiceId, requireActive: false, ct);
        if (target.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(target.ErrorCode!);
        }

        // An authority whose plugin does not declare revoke is never asked to: its certificates are only ever cancelled.
        if (!target.Value!.CanRevoke)
        {
            return Result<CertificateDetailsDto>.FailureCode(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        }

        var (service, order, server) = target.Value!;
        var revoked = await _retirement.RevokeAsync(order, server, Reason, ct);
        if (revoked.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(revoked.ErrorCode!);
        }

        await _activity.RecordAsync(new ActivityLogEntry(service.ClientId, $"Revoked the certificate of service #{service.Id}"), ct);
        await _context.SaveChangesAsync(ct);
        return Result<CertificateDetailsDto>.Success(CertificateDetailsDto.From(order, null, forStaff: true, canRevoke: target.Value!.CanRevoke));
    }
}
