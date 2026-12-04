using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Innovayse.Hostpanel.Shared.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.ReissueMyCertificate;

/// <summary>
/// Reissues the issued certificate of the calling client's own service with a new CSR. The CSR is checked like a first order;
/// the certificate already issued stays downloadable until the reissued one is stored.
/// </summary>
public sealed class ReissueMyCertificateHandler
{
    /// <summary>The rule that says a client may only touch their own services.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Finds the certificate of the service.</summary>
    private readonly CertificateTargetResolver _targets;

    /// <summary>Reads the product the certificate is ordered as.</summary>
    private readonly CertificateProductCatalog _catalog;

    /// <summary>Creates the gateway for the authority account.</summary>
    private readonly ICertificateGatewayFactory _gateways;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Writes the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>The clock the reissue is dated by.</summary>
    private readonly IClock _clock;

    /// <summary>How long to wait before asking about the reissue.</summary>
    private readonly IOptions<CertificateOptions> _options;

    /// <summary>Logs a failure by code and ids only.</summary>
    private readonly ILogger<ReissueMyCertificateHandler> _logger;

    /// <summary>Initializes a new instance of <see cref="ReissueMyCertificateHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only touch their own services.</param>
    /// <param name="targets">Finds the certificate of the service.</param>
    /// <param name="catalog">Reads the product the certificate is ordered as.</param>
    /// <param name="gateways">Creates the gateway for the authority account.</param>
    /// <param name="context">The module's data context.</param>
    /// <param name="activity">Writes the client's activity log.</param>
    /// <param name="clock">The clock the reissue is dated by.</param>
    /// <param name="options">How long to wait before asking about the reissue.</param>
    /// <param name="logger">Logs a failure by code and ids only.</param>
    public ReissueMyCertificateHandler(
        IServiceOwnership ownership,
        CertificateTargetResolver targets,
        CertificateProductCatalog catalog,
        ICertificateGatewayFactory gateways,
        IHostpanelDbContext context,
        IActivityLogger activity,
        IClock clock,
        IOptions<CertificateOptions> options,
        ILogger<ReissueMyCertificateHandler> logger)
    {
        _ownership = ownership;
        _targets = targets;
        _catalog = catalog;
        _gateways = gateways;
        _context = context;
        _activity = activity;
        _clock = clock;
        _options = options;
        _logger = logger;
    }

    /// <summary>Handles <see cref="ReissueMyCertificateCommand"/>.</summary>
    /// <param name="cmd">The command. It names no account: this acts on the caller's own service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The certificate after the reissue, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_CERTIFICATE</c>,
    /// <c>CERTIFICATE_ORDER_STATE_INVALID</c> when it is not issued (a reissue already in progress included), a CSR or request code (<c>CERTIFICATE_*</c>), the authority's
    /// refusal (<c>PANEL_*</c>) or <c>SERVICE_CERTIFICATE_UPSTREAM_FAILED</c>.
    /// </returns>
    public async Task<Result<CertificateDetailsDto>> HandleAsync(ReissueMyCertificateCommand cmd, CancellationToken ct)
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
        if (order.Status is not CertificateOrderStatus.Issued || order.ProvisioningRef is not { } reference)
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

        // The organization was verified with the first order; a reissue changes the key and the names, not the organization.
        var checkedRequest = CertificateRequestChecker.Check(product.Value!, csr.Value!, cmd.Sans, cmd.DcvMethod, cmd.ApproverEmail, order.Organization, cmd.ApproverEmails);
        if (checkedRequest.IsFailure)
        {
            return Result<CertificateDetailsDto>.FailureCode(checkedRequest.ErrorCode!);
        }

        var request = checkedRequest.Value!;
        var csrPem = cmd.CsrPem.Trim();

        // Claimed and saved before the authority is called: the certificate moves to reissuing, so of two attempts that read the
        // same version (a second reissue, a renewal, the background job) only one saves, and one that reads after the save is
        // refused above; only one reissue ever reaches the authority. The new request is saved with the claim, so a reissue whose
        // answer is lost records it once the background job resolves the reissue.
        var claimedAt = _clock.UtcNow;
        order.ClaimReissue(
            new CertificateRequestDetails(csrPem, request.CommonName, request.Sans, request.DcvMethod, request.ApproverEmail, request.ApproverEmails),
            claimedAt + _options.Value.RecheckAfter,
            claimedAt);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result<CertificateDetailsDto>.FailureCode(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
        }

        var reissued = await PanelCall.RunAsync(
            () => _gateways.CreateFor(server).ReissueAsync(
                new CertificateReissueInstruction(
                    order.ServiceId, reference, csrPem, request.CommonName, request.Sans, request.DcvMethod, request.ApproverEmail, request.ApproverEmails), ct),
            _logger, "Reissuing a certificate", order.ServiceId, server.Id, ct,
            HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);
        if (reissued.IsFailure)
        {
            var failedAt = _clock.UtcNow;
            if (reissued.ErrorCode == HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED)
            {
                // Whether the authority took the reissue is unknown: it stays reissuing and the background job reads the order.
                order.RecordReissueUnfinished(failedAt + _options.Value.RecheckAfter, failedAt);
            }
            else
            {
                // A coded refusal: nothing changed at the authority, so the issued certificate stands and the new request is dropped.
                order.RecordReissueRefused(failedAt);
            }

            await _context.SaveChangesAsync(ct);
            return Result<CertificateDetailsDto>.FailureCode(reissued.ErrorCode!);
        }

        var state = reissued.Value!;
        var now = _clock.UtcNow;
        order.RecordReissued(state.ProvisioningRef, state.Status, state.ValidationSteps, now + _options.Value.RecheckAfter, now);
        await _activity.RecordAsync(
            new ActivityLogEntry(service.ClientId, $"Requested a reissue of the certificate of service #{service.Id} for {request.CommonName}"), ct);
        await _context.SaveChangesAsync(ct);

        return Result<CertificateDetailsDto>.Success(CertificateDetailsDto.From(order, product.Value, forStaff: false));
    }
}
