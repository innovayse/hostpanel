using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Certificates.Queries.DownloadMyCertificate;

/// <summary>
/// Answers the stored issued certificate of the calling client's own service. It reads only what the host stored, so a download
/// never waits on the authority; a revoked or expired certificate is still answered, for the client's records.
/// </summary>
public sealed class DownloadMyCertificateHandler
{
    /// <summary>The rule that says a client may only touch their own services.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Finds the certificate of the service.</summary>
    private readonly CertificateTargetResolver _targets;

    /// <summary>Initializes a new instance of <see cref="DownloadMyCertificateHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only touch their own services.</param>
    /// <param name="targets">Finds the certificate of the service.</param>
    public DownloadMyCertificateHandler(IServiceOwnership ownership, CertificateTargetResolver targets)
    {
        _ownership = ownership;
        _targets = targets;
    }

    /// <summary>Handles <see cref="DownloadMyCertificateQuery"/>.</summary>
    /// <param name="query">The query. It names no account: this reads the caller's own service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The certificate, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_CERTIFICATE</c> or <c>CERTIFICATE_NOT_ISSUED</c>.</returns>
    public async Task<Result<IssuedCertificateDto>> HandleAsync(DownloadMyCertificateQuery query, CancellationToken ct)
    {
        var ownership = await _ownership.RequireOwnedByCallerAsync(query.ServiceId, ct);
        if (ownership.IsFailure)
        {
            return Result<IssuedCertificateDto>.FailureCode(ownership.ErrorCode!);
        }

        var target = await _targets.ResolveAsync(query.ServiceId, requireActive: false, ct);
        if (target.IsFailure)
        {
            return Result<IssuedCertificateDto>.FailureCode(target.ErrorCode!);
        }

        var order = target.Value!.Order;
        if (order.CertificatePem is not { } pem || order.SerialNumber is not { } serial
            || order.NotBefore is not { } notBefore || order.NotAfter is not { } notAfter)
        {
            return Result<IssuedCertificateDto>.FailureCode(HostpanelErrorCodes.CERTIFICATE_NOT_ISSUED);
        }

        return Result<IssuedCertificateDto>.Success(new IssuedCertificateDto(pem, order.ChainPem ?? string.Empty, serial, notBefore, notAfter));
    }
}
