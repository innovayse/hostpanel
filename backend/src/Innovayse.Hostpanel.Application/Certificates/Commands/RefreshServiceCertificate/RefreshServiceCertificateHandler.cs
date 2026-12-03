using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.RefreshServiceCertificate;

/// <summary>
/// Brings the certificate of a service up to date for staff: places a submission still waiting (under its saved reference),
/// reads where the order stands, and stores the certificate once it is issued.
/// </summary>
public sealed class RefreshServiceCertificateHandler
{
    /// <summary>Finds the certificate of the service.</summary>
    private readonly CertificateTargetResolver _targets;

    /// <summary>Places and refreshes the order.</summary>
    private readonly CertificateOrderProcessor _processor;

    /// <summary>Initializes a new instance of <see cref="RefreshServiceCertificateHandler"/>.</summary>
    /// <param name="targets">Finds the certificate of the service.</param>
    /// <param name="processor">Places and refreshes the order.</param>
    public RefreshServiceCertificateHandler(CertificateTargetResolver targets, CertificateOrderProcessor processor)
    {
        _targets = targets;
        _processor = processor;
    }

    /// <summary>Handles <see cref="RefreshServiceCertificateCommand"/>.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The certificate after the refresh, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_CERTIFICATE</c>, a <c>PANEL_*</c> code or
    /// <c>SERVICE_CERTIFICATE_UPSTREAM_FAILED</c>.
    /// </returns>
    public async Task<Result<CertificateDetailsDto>> HandleAsync(RefreshServiceCertificateCommand cmd, CancellationToken ct)
    {
        var target = await _targets.ResolveAsync(cmd.ServiceId, requireActive: false, ct);
        if (target.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(target.ErrorCode!);
        }

        var (service, order, server) = target.Value!;
        var refreshed = await _processor.RefreshAsync(order, service.ClientId, server, ct);
        return refreshed.IsFailure
            ? Result<CertificateDetailsDto>.FailureCode(refreshed.ErrorCode!)
            : Result<CertificateDetailsDto>.Success(CertificateDetailsDto.From(order, null, forStaff: true, canRevoke: target.Value!.CanRevoke));
    }
}
