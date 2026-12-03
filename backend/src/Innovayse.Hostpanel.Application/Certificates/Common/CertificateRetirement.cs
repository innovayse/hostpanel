using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>
/// Ends a certificate at the authority: cancels an order that is not issued, or revokes an issued certificate. Shared by the
/// staff actions and the termination of a service, so both follow one rule: a cancel for what is not issued, and a revoke,
/// which cannot be undone, only for an issued certificate, only when asked for, and only on an authority whose plugin declares
/// that it can revoke.
/// </summary>
public sealed class CertificateRetirement
{
    /// <summary>The statuses a cancel applies to: nothing is issued yet.</summary>
    private static readonly CertificateOrderStatus[] Cancellable =
    [
        CertificateOrderStatus.AwaitingConfiguration,
        CertificateOrderStatus.Submitting,
        CertificateOrderStatus.Pending,
        CertificateOrderStatus.Validating,
    ];

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Creates the gateway for an authority account.</summary>
    private readonly ICertificateGatewayFactory _gateways;

    /// <summary>The clock the change is dated by.</summary>
    private readonly IClock _clock;

    /// <summary>Logs a failure by code and ids only.</summary>
    private readonly ILogger<CertificateRetirement> _logger;

    /// <summary>Initializes a new instance of the <see cref="CertificateRetirement"/> class.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="gateways">Creates the gateway for an authority account.</param>
    /// <param name="clock">The clock the change is dated by.</param>
    /// <param name="logger">Logs a failure by code and ids only.</param>
    public CertificateRetirement(IHostpanelDbContext context, ICertificateGatewayFactory gateways, IClock clock, ILogger<CertificateRetirement> logger)
    {
        _context = context;
        _gateways = gateways;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Tells whether a certificate is in a status a cancel applies to.</summary>
    /// <param name="order">The certificate.</param>
    /// <returns><see langword="true"/> when nothing is issued yet.</returns>
    public static bool IsCancellable(CertificateOrder order) => Cancellable.Contains(order.Status);

    /// <summary>
    /// Cancels an order that is not issued. A submission whose answer was lost is first looked up under its reference, so an
    /// order the authority holds is cancelled there too; a certificate never submitted is cancelled at the host only.
    /// </summary>
    /// <param name="order">The certificate, tracked.</param>
    /// <param name="server">The authority account.</param>
    /// <param name="reason">The host's reason, for the authority's records.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, <c>CERTIFICATE_ORDER_STATE_INVALID</c> when it is issued or already ended, or the code of what failed.</returns>
    public async Task<Result> CancelAsync(CertificateOrder order, ServerConnectionDto server, string reason, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(server);
        if (!IsCancellable(order))
        {
            return Result.FailureCode(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
        }

        var gateway = _gateways.CreateFor(server);
        var reference = order.ProvisioningRef;
        if (reference is null && order.Status is CertificateOrderStatus.Submitting)
        {
            var found = await PanelCall.RunAsync(
                () => gateway.FindOrderAsync(order.ServiceReference, ct),
                _logger, "Finding a certificate order to cancel", order.ServiceId, server.Id, ct,
                HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);
            if (found.IsFailure)
            {
                // Unknown whether the authority holds an order: nothing is marked, so the cancel can be tried again.
                return Result.FailureCode(found.ErrorCode!);
            }

            reference = found.Value?.ProvisioningRef;
        }

        if (reference is not null)
        {
            var cancelled = await PanelCall.RunAsync(
                () => gateway.CancelAsync(new CertificateActionInstruction(order.ServiceId, reference, reason), ct),
                _logger, "Cancelling a certificate order", order.ServiceId, server.Id, ct,
                HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);
            if (cancelled.IsFailure)
            {
                return cancelled;
            }
        }

        order.MarkCancelled(_clock.UtcNow);
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }

    /// <summary>Revokes an issued certificate. Irreversible.</summary>
    /// <param name="order">The certificate, tracked.</param>
    /// <param name="server">The authority account.</param>
    /// <param name="reason">The host's reason, for the authority's records.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the authority's plugin does not declare revoke,
    /// <c>CERTIFICATE_ORDER_STATE_INVALID</c> when it is neither issued nor being reissued, or the code of what failed.
    /// </returns>
    public async Task<Result> RevokeAsync(CertificateOrder order, ServerConnectionDto server, string reason, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(server);
        if (!_gateways.CanRevoke(server))
        {
            return Result.FailureCode(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        }

        if (order.Status is not (CertificateOrderStatus.Issued or CertificateOrderStatus.Reissuing) || order.ProvisioningRef is not { } reference)
        {
            return Result.FailureCode(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
        }

        var revoked = await PanelCall.RunAsync(
            () => _gateways.CreateFor(server).RevokeAsync(new CertificateActionInstruction(order.ServiceId, reference, reason), ct),
            _logger, "Revoking a certificate", order.ServiceId, server.Id, ct,
            HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);
        if (revoked.IsFailure)
        {
            return revoked;
        }

        order.MarkRevoked(_clock.UtcNow);
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
