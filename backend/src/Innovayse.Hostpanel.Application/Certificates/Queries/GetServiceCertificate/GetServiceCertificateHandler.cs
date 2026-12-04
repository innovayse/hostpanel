using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Certificates.Queries.GetServiceCertificate;

/// <summary>Reads the certificate of a service for staff, with the authority's references and the product as the authority lists it.</summary>
public sealed class GetServiceCertificateHandler
{
    /// <summary>Finds the certificate of the service.</summary>
    private readonly CertificateTargetResolver _targets;

    /// <summary>Reads the product the certificate is ordered as.</summary>
    private readonly CertificateProductCatalog _catalog;

    /// <summary>Initializes a new instance of <see cref="GetServiceCertificateHandler"/>.</summary>
    /// <param name="targets">Finds the certificate of the service.</param>
    /// <param name="catalog">Reads the product the certificate is ordered as.</param>
    public GetServiceCertificateHandler(CertificateTargetResolver targets, CertificateProductCatalog catalog)
    {
        _targets = targets;
        _catalog = catalog;
    }

    /// <summary>Handles <see cref="GetServiceCertificateQuery"/>.</summary>
    /// <param name="query">The query.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The certificate, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_CERTIFICATE</c>, <c>SERVICE_NO_SERVER_ASSIGNED</c> or <c>SERVER_NOT_CERTIFICATE</c>.</returns>
    public async Task<Result<CertificateDetailsDto>> HandleAsync(GetServiceCertificateQuery query, CancellationToken ct)
    {
        var target = await _targets.ResolveAsync(query.ServiceId, requireActive: false, ct);
        if (target.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(target.ErrorCode!);
        }

        var product = await _catalog.FindAsync(target.Value!.Server, target.Value.Order.ProductCode, ct);
        return Result<CertificateDetailsDto>.Success(CertificateDetailsDto.From(target.Value.Order, product.Value, forStaff: true, canRevoke: target.Value.CanRevoke));
    }
}
