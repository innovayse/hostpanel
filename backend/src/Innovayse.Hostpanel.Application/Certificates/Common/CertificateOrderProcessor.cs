using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Innovayse.Hostpanel.Shared.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>
/// The two steps every certificate use case and the background job share: placing a submitted order without ever buying twice,
/// and bringing a placed order up to date (storing the certificate once it is issued). Each step saves what it learned.
/// </summary>
/// <remarks>
/// Placing first asks the plugin for an order under the saved <see cref="CertificateOrder.ServiceReference"/> and orders only when
/// there is none, so an answer lost after the authority took the order is recovered, not bought again. A refusal about the
/// request sends the certificate back to the client with the refusal's code; an unknown outcome or a refusal about the account
/// (no balance, wrong credentials, the plugin off) keeps it submitting for the next attempt. Nothing of the CSR, the approver or
/// the organization is logged.
/// </remarks>
public sealed class CertificateOrderProcessor
{
    /// <summary>The refusals that are about the request, so the client must change it; every other failure is retried.</summary>
    private static readonly HashSet<string> RequestRefusals = new(StringComparer.Ordinal)
    {
        HostpanelErrorCodes.PANEL_CSR_INVALID,
        HostpanelErrorCodes.PANEL_DCV_METHOD_NOT_ALLOWED,
        HostpanelErrorCodes.PANEL_PRODUCT_UNKNOWN,
        HostpanelErrorCodes.PANEL_PACKAGE_UNKNOWN,
        HostpanelErrorCodes.PANEL_VALIDATION_FAILED,
        HostpanelErrorCodes.PANEL_DOMAIN_INVALID,
        HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED,
        HostpanelErrorCodes.PANEL_REFUSED,
    };

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Creates the gateway for an authority account.</summary>
    private readonly ICertificateGatewayFactory _gateways;

    /// <summary>Reads the client's contact for the order.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Writes the client's activity log for a renewal it starts.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>The clock every moment is read from.</summary>
    private readonly IClock _clock;

    /// <summary>How long to wait before asking about an order again.</summary>
    private readonly IOptions<CertificateOptions> _options;

    /// <summary>Logs a refusal or a failure by code and ids, never by content.</summary>
    private readonly ILogger<CertificateOrderProcessor> _logger;

    /// <summary>Initializes a new instance of the <see cref="CertificateOrderProcessor"/> class.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="gateways">Creates the gateway for an authority account.</param>
    /// <param name="bus">Reads the client's contact for the order.</param>
    /// <param name="activity">Writes the client's activity log for a renewal it starts.</param>
    /// <param name="clock">The clock every moment is read from.</param>
    /// <param name="options">How long to wait before asking about an order again.</param>
    /// <param name="logger">Logs a refusal or a failure by code and ids, never by content.</param>
    public CertificateOrderProcessor(
        IHostpanelDbContext context,
        ICertificateGatewayFactory gateways,
        IMessageBus bus,
        IActivityLogger activity,
        IClock clock,
        IOptions<CertificateOptions> options,
        ILogger<CertificateOrderProcessor> logger)
    {
        _context = context;
        _gateways = gateways;
        _bus = bus;
        _activity = activity;
        _clock = clock;
        _options = options;
        _logger = logger;
    }

    /// <summary>
    /// Places a submitted order (a first order or a renewal), or finds the one an earlier attempt placed, and saves the outcome.
    /// The certificate must be <see cref="CertificateOrderStatus.Submitting"/>; the caller's unsaved changes (the submission, its
    /// activity line) are saved with the claim, before the authority is called.
    /// </summary>
    /// <param name="order">The certificate, tracked.</param>
    /// <param name="clientId">The client the service belongs to.</param>
    /// <param name="server">The authority account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success when the order is placed or will be retried, the refusal's code when the authority refused the request (the
    /// certificate is then back with the client), or <c>CERTIFICATE_ORDER_STATE_INVALID</c> when another attempt changed the
    /// certificate first (nothing is sent to the authority, and the certificate is no longer tracked by this context).
    /// </returns>
    public async Task<Result> PlaceAsync(CertificateOrder order, int clientId, ServerConnectionDto server, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(server);
        if (order.Status is not CertificateOrderStatus.Submitting)
        {
            return Result.FailureCode(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
        }

        // Claimed and saved before the authority is called: of two attempts that read the same version (the client's submission,
        // a renewal, the background job) only one saves, so only one ever orders or renews.
        var claimedAt = _clock.UtcNow;
        order.ClaimPlacement(claimedAt + _options.Value.RecheckAfter, claimedAt);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            _context.Detach(order);
            _logger.LogInformation("The certificate of service {ServiceId} was changed by another attempt; this one stops.", order.ServiceId);
            return Result.FailureCode(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
        }

        var client = await _bus.GetRequiredClientBriefAsync(clientId, withEmail: true, ct);
        var request = CertificateOrderInstruction.For(order, clientId, client.Email, $"{client.FirstName} {client.LastName}".Trim());
        var gateway = _gateways.CreateFor(server);
        var previous = order.PreviousProvisioningRef;

        var placed = await PanelCall.RunAsync(
            async () => await gateway.FindOrderAsync(order.ServiceReference, ct)
                ?? (previous is null ? await gateway.OrderAsync(request, ct) : await gateway.RenewAsync(request, previous, ct)),
            _logger, previous is null ? "Ordering a certificate" : "Renewing a certificate", order.ServiceId, server.Id, ct,
            HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);

        var now = _clock.UtcNow;
        if (placed.IsFailure)
        {
            if (RequestRefusals.Contains(placed.ErrorCode!))
            {
                order.RecordSubmissionRefused(placed.ErrorCode!, now);
                await _context.SaveChangesAsync(ct);
                return Result.FailureCode(placed.ErrorCode!);
            }

            // Not about the request: the order may exist or the account cannot order now. Kept for the next attempt.
            order.RecordSubmissionUnfinished(now + _options.Value.RecheckAfter, now);
            await _context.SaveChangesAsync(ct);
            return Result.Success();
        }

        if (placed.Value is not { } state)
        {
            order.RecordSubmissionUnfinished(now + _options.Value.RecheckAfter, now);
            await _context.SaveChangesAsync(ct);
            return Result.Success();
        }

        order.RecordPlaced(state.ProvisioningRef, state.Status, state.ValidationSteps, now + _options.Value.RecheckAfter, now);
        await _context.SaveChangesAsync(ct);

        if (state.Status is CertificateOrderStatus.Issued)
        {
            await StoreIssuedAsync(order, gateway, server, ct);
        }

        return Result.Success();
    }

    /// <summary>
    /// Starts the renewal a paid invoice line bought, once: a new order linked to the current one, placed through
    /// <see cref="PlaceAsync"/>; or, when the stored CSR no longer passes the host's checks, a renewal that awaits the client's new
    /// request. The certificate must be issued or expired. The paid line is recorded with the renewal, so a repeated event or a
    /// due renewal never starts it a second time.
    /// </summary>
    /// <param name="order">The certificate, tracked.</param>
    /// <param name="clientId">The client the service belongs to.</param>
    /// <param name="server">The authority account.</param>
    /// <param name="invoiceItemId">The paid invoice line.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success when the renewal is placed, will be retried or awaits the client's request; the refusal's code when the authority
    /// refused it; or <c>CERTIFICATE_ORDER_STATE_INVALID</c> when the certificate cannot be renewed now or another attempt
    /// changed it first.
    /// </returns>
    public async Task<Result> StartPaidRenewalAsync(
        CertificateOrder order, int clientId, ServerConnectionDto server, int invoiceItemId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(server);
        if (order.Status is not (CertificateOrderStatus.Issued or CertificateOrderStatus.Expired) || order.ProvisioningRef is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
        }

        var now = _clock.UtcNow;
        if (CsrInspector.Inspect(order.CsrPem).IsFailure)
        {
            // The stored request no longer meets the host's checks: the client sends a new CSR, placed as the renewal.
            order.AwaitRenewalRequest(now, invoiceItemId);
            await _activity.RecordAsync(
                new ActivityLogEntry(clientId, $"The certificate renewal of service #{order.ServiceId} awaits a new CSR"), ct);
            try
            {
                await _context.SaveChangesAsync(ct);
            }
            catch (ConcurrencyConflictException)
            {
                _context.Detach(order);
                _logger.LogInformation("The certificate of service {ServiceId} was changed by another attempt; this one stops.", order.ServiceId);
                return Result.FailureCode(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
            }

            return Result.Success();
        }

        order.BeginRenewal(now, invoiceItemId);
        await _activity.RecordAsync(
            new ActivityLogEntry(clientId, $"Started the paid certificate renewal of service #{order.ServiceId} (invoice line #{invoiceItemId})"), ct);

        // Saved with the claim before the authority is called: the new reference and the paid line survive a lost answer, and a
        // repeated event or the background job cannot renew a second time.
        return await PlaceAsync(order, clientId, server, ct);
    }

    /// <summary>
    /// Brings a certificate up to date: starts a paid renewal that waited for a reissue, places it again when it is still submitting, asks the authority where a placed order
    /// stands, stores the certificate once it is issued, and marks an issued certificate past its validity as expired.
    /// </summary>
    /// <param name="order">The certificate, tracked.</param>
    /// <param name="clientId">The client the service belongs to.</param>
    /// <param name="server">The authority account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the code of what failed.</returns>
    public async Task<Result> RefreshAsync(CertificateOrder order, int clientId, ServerConnectionDto server, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(server);

        var now = _clock.UtcNow;
        var expired = order.ExpireIfPast(now);
        if (order.CanStartDueRenewal)
        {
            // A renewal paid while the certificate was being reissued: the reissue has resolved, so it is started now, once.
            return await StartPaidRenewalAsync(order, clientId, server, order.RenewalInvoiceItemId!.Value, ct);
        }

        if (expired)
        {
            await _context.SaveChangesAsync(ct);
            return Result.Success();
        }

        if (order.Status is CertificateOrderStatus.Submitting)
        {
            return await PlaceAsync(order, clientId, server, ct);
        }

        if (order.Status is CertificateOrderStatus.Reissuing)
        {
            // Inside its claim the reissue's own attempt still runs and records its outcome; only after it is the order read.
            return order.NextCheckAt is { } due && due <= now
                ? await ResolveReissueAsync(order, server, ct)
                : Result.Success();
        }

        if (order.ProvisioningRef is not { } reference
            || order.Status is not (CertificateOrderStatus.Pending or CertificateOrderStatus.Validating or CertificateOrderStatus.Issued))
        {
            return Result.Success();
        }

        var gateway = _gateways.CreateFor(server);
        var read = await PanelCall.RunAsync(
            () => gateway.GetStatusAsync(order.ServiceId, reference, ct),
            _logger, "Reading a certificate order", order.ServiceId, server.Id, ct,
            HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);
        if (read.IsFailure)
        {
            return Result.FailureCode(read.ErrorCode!);
        }

        var state = read.Value!;
        var wasIssued = order.Status is CertificateOrderStatus.Issued;
        if (wasIssued && state.Status is CertificateOrderStatus.Issued)
        {
            // Nothing new: the stored certificate is the current one.
            return Result.Success();
        }

        if (!string.Equals(state.ProvisioningRef, reference, StringComparison.Ordinal))
        {
            _logger.LogWarning("The certificate plugin answered another order for service {ServiceId}; the answer is ignored.", order.ServiceId);
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);
        }

        order.RecordStatus(state.Status, state.ValidationSteps, now + _options.Value.RecheckAfter, now);
        await _context.SaveChangesAsync(ct);

        return state.Status is CertificateOrderStatus.Issued
            ? await StoreIssuedAsync(order, gateway, server, ct)
            : Result.Success();
    }

    /// <summary>
    /// Resolves a reissue whose answer was lost by reading where the order stands; the reissue itself is never sent again. An
    /// order the authority reports issued has its certificate downloaded and stored (the reissued one, or the old one again when
    /// the reissue never arrived), which ends the reissue; any other status is recorded as the authority reports it.
    /// </summary>
    /// <param name="order">The certificate, reissuing and tracked.</param>
    /// <param name="server">The authority account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the code of what failed; the background job asks again at the next check.</returns>
    private async Task<Result> ResolveReissueAsync(CertificateOrder order, ServerConnectionDto server, CancellationToken ct)
    {
        var reference = order.ProvisioningRef!;
        var gateway = _gateways.CreateFor(server);
        var read = await PanelCall.RunAsync(
            () => gateway.GetStatusAsync(order.ServiceId, reference, ct),
            _logger, "Reading a reissued certificate order", order.ServiceId, server.Id, ct,
            HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);
        var now = _clock.UtcNow;
        if (read.IsFailure)
        {
            order.RecordReissueUnfinished(now + _options.Value.RecheckAfter, now);
            await _context.SaveChangesAsync(ct);
            return Result.FailureCode(read.ErrorCode!);
        }

        // A reissue may name the order anew, so the reference the authority answers is taken. An issued answer is recorded as
        // validating until the certificate is in hand, like any order.
        var state = read.Value!;
        try
        {
            order.ResolveReissue(state.ProvisioningRef, state.Status, state.ValidationSteps, now + _options.Value.RecheckAfter, now);
        }
        catch (DomainRuleException ex)
        {
            _logger.LogWarning("The certificate plugin answered a status for service {ServiceId} the host cannot record: {ErrorCode}.", order.ServiceId, ex.Code);
            order.RecordReissueUnfinished(now + _options.Value.RecheckAfter, now);
            await _context.SaveChangesAsync(ct);
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);
        }

        await _context.SaveChangesAsync(ct);
        return state.Status is CertificateOrderStatus.Issued
            ? await StoreIssuedAsync(order, gateway, server, ct)
            : Result.Success();
    }

    /// <summary>Downloads and stores the issued certificate of the current order.</summary>
    /// <param name="order">The certificate, tracked.</param>
    /// <param name="gateway">The gateway of its account.</param>
    /// <param name="server">The authority account, for the log.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or the code of what failed; the background job tries again.</returns>
    private async Task<Result> StoreIssuedAsync(CertificateOrder order, ICertificateGateway gateway, ServerConnectionDto server, CancellationToken ct)
    {
        var reference = order.ProvisioningRef!;
        var downloaded = await PanelCall.RunAsync(
            () => gateway.DownloadAsync(order.ServiceId, reference, ct),
            _logger, "Downloading a certificate", order.ServiceId, server.Id, ct,
            HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);
        if (downloaded.IsFailure)
        {
            return Result.FailureCode(downloaded.ErrorCode!);
        }

        var issued = downloaded.Value!;
        try
        {
            order.RecordIssued(issued.CertificatePem, issued.ChainPem, issued.SerialNumber, issued.NotBefore, issued.NotAfter, _clock.UtcNow);
            SettlePendingReissueRequest(order, issued.CertificatePem);
        }
        catch (DomainRuleException ex)
        {
            _logger.LogWarning("The certificate plugin answered a certificate for service {ServiceId} the host cannot store: {ErrorCode}.", order.ServiceId, ex.Code);
            return Result.FailureCode(HostpanelErrorCodes.CERTIFICATE_ISSUED_INVALID);
        }

        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>
    /// Decides, from the stored certificate, which request a reissue whose answer was lost left behind: the reissue's request when
    /// the certificate certifies its key, otherwise the old one, since the reissue never reached the authority.
    /// </summary>
    /// <param name="order">The certificate, just recorded issued.</param>
    /// <param name="certificatePem">The stored leaf certificate.</param>
    private void SettlePendingReissueRequest(CertificateOrder order, string certificatePem)
    {
        if (order.PendingReissueRequest is not { } pending)
        {
            return;
        }

        var reissued = CsrInspector.CertifiesKeyOf(certificatePem, pending.CsrPem);
        order.SettlePendingReissueRequest(reissued);
        if (!reissued)
        {
            _logger.LogInformation(
                "The certificate stored for service {ServiceId} does not certify the reissue's key; the reissue never reached the authority and its request is discarded.",
                order.ServiceId);
        }
    }
}
