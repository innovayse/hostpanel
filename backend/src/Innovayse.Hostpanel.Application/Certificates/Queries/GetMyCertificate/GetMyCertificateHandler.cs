using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Certificates.Queries.GetMyCertificate;

/// <summary>
/// Reads the certificate of the calling client's own service. The product is read from the authority so the portal can show
/// what the certificate covers; when the authority cannot be asked the certificate is still shown, without it.
/// </summary>
public sealed class GetMyCertificateHandler
{
    /// <summary>The rule that says a client may only touch their own services.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Finds the certificate of the service.</summary>
    private readonly CertificateTargetResolver _targets;

    /// <summary>Reads the product the certificate is ordered as.</summary>
    private readonly CertificateProductCatalog _catalog;

    /// <summary>Initializes a new instance of <see cref="GetMyCertificateHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only touch their own services.</param>
    /// <param name="targets">Finds the certificate of the service.</param>
    /// <param name="catalog">Reads the product the certificate is ordered as.</param>
    public GetMyCertificateHandler(IServiceOwnership ownership, CertificateTargetResolver targets, CertificateProductCatalog catalog)
    {
        _ownership = ownership;
        _targets = targets;
        _catalog = catalog;
    }

    /// <summary>Handles <see cref="GetMyCertificateQuery"/>.</summary>
    /// <param name="query">The query. It names no account: this reads the caller's own service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The certificate, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_CERTIFICATE</c>, <c>SERVICE_NO_SERVER_ASSIGNED</c> or <c>SERVER_NOT_CERTIFICATE</c>.</returns>
    public async Task<Result<CertificateDetailsDto>> HandleAsync(GetMyCertificateQuery query, CancellationToken ct)
    {
        var ownership = await _ownership.RequireOwnedByCallerAsync(query.ServiceId, ct);
        if (ownership.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(ownership.ErrorCode!);
        }

        // A suspended or terminated service still shows its certificate; only the actions need an active one.
        var target = await _targets.ResolveAsync(query.ServiceId, requireActive: false, ct);
        if (target.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(target.ErrorCode!);
        }

        var product = await _catalog.FindAsync(target.Value!.Server, target.Value.Order.ProductCode, ct);
        return Result<CertificateDetailsDto>.Success(CertificateDetailsDto.From(target.Value.Order, product.Value, forStaff: false));
    }
}
