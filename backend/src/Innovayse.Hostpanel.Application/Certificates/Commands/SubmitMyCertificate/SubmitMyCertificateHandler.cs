using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.SubmitMyCertificate;

/// <summary>
/// Configures and orders the certificate of the calling client's own service. The CSR is parsed and checked (signature, key
/// algorithm and size, names) and the request is checked against the product before anything is ordered; then the request
/// is saved under its idempotency reference and only then sent to the authority, so a lost answer never buys twice.
/// </summary>
public sealed class SubmitMyCertificateHandler
{
    /// <summary>The rule that says a client may only touch their own services.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Finds the certificate of the service.</summary>
    private readonly CertificateTargetResolver _targets;

    /// <summary>Reads the product the certificate is ordered as.</summary>
    private readonly CertificateProductCatalog _catalog;

    /// <summary>Places the order.</summary>
    private readonly CertificateOrderProcessor _processor;

    /// <summary>Writes the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>The clock the submission is dated by.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes a new instance of <see cref="SubmitMyCertificateHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only touch their own services.</param>
    /// <param name="targets">Finds the certificate of the service.</param>
    /// <param name="catalog">Reads the product the certificate is ordered as.</param>
    /// <param name="processor">Places the order.</param>
    /// <param name="activity">Writes the client's activity log.</param>
    /// <param name="clock">The clock the submission is dated by.</param>
    public SubmitMyCertificateHandler(
        IServiceOwnership ownership,
        CertificateTargetResolver targets,
        CertificateProductCatalog catalog,
        CertificateOrderProcessor processor,
        IActivityLogger activity,
        IClock clock)
    {
        _ownership = ownership;
        _targets = targets;
        _catalog = catalog;
        _processor = processor;
        _activity = activity;
        _clock = clock;
    }

    /// <summary>Handles <see cref="SubmitMyCertificateCommand"/>.</summary>
    /// <param name="cmd">The command. It names no account: this acts on the caller's own service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The certificate after the submission (submitting while the outcome is unknown, otherwise where the authority put it), or
    /// <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_CERTIFICATE</c>, <c>CERTIFICATE_ORDER_STATE_INVALID</c> when
    /// it is already submitted, a CSR or request code (<c>CERTIFICATE_*</c>), or the authority's refusal (<c>PANEL_*</c>).
    /// </returns>
    public async Task<Result<CertificateDetailsDto>> HandleAsync(SubmitMyCertificateCommand cmd, CancellationToken ct)
    {
        var ownership = await _ownership.RequireOwnedByCallerAsync(cmd.ServiceId, ct);
        if (ownership.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(ownership.ErrorCode!);
        }

        var target = await _targets.ResolveAsync(cmd.ServiceId, requireActive: true, ct);
        if (target.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(target.ErrorCode!);
        }

        var (service, order, server) = target.Value!;
        if (order.Status is not CertificateOrderStatus.AwaitingConfiguration)
        {
            return Result<CertificateDetailsDto>.FailureCode(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
        }

        var csr = CsrInspector.Inspect(cmd.CsrPem);
        if (csr.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(csr.ErrorCode!);
        }

        var product = await _catalog.FindAsync(server, order.ProductCode, ct);
        if (product.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(product.ErrorCode!);
        }

        var checkedRequest = CertificateRequestChecker.Check(product.Value!, csr.Value!, cmd.Sans, cmd.DcvMethod, cmd.ApproverEmail, cmd.Organization, cmd.ApproverEmails);
        if (checkedRequest.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(checkedRequest.ErrorCode!);
        }

        var request = checkedRequest.Value!;
        order.Submit(cmd.CsrPem.Trim(), request.CommonName, request.Sans, request.DcvMethod, request.ApproverEmail, request.Organization, _clock.UtcNow,
            request.ApproverEmails);
        await _activity.RecordAsync(
            new ActivityLogEntry(service.ClientId, $"Submitted the certificate request of service #{service.Id} for {request.CommonName}"), ct);

        // The processor saves the submission with its claim before the authority is called: the reference and the request survive
        // a lost answer, the retry finds the order, and a concurrent submission or the background job cannot place it a second
        // time. A refused renewal keeps waiting for a corrected request, linked to the order it renews.
        var placed = await _processor.PlaceAsync(order, service.ClientId, server, ct);
        return placed.IsFailure
            ? Result<CertificateDetailsDto>.FailureCode(placed.ErrorCode!)
            : Result<CertificateDetailsDto>.Success(CertificateDetailsDto.From(order, product.Value, forStaff: false));
    }
}
