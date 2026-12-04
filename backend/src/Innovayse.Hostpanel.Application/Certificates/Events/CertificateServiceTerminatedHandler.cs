using Innovayse.Hostpanel.Application.Admin.Common;
using Innovayse.Hostpanel.Application.Admin.Queries.GetSettingValues;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.Domain.Provisioning.Events;
using Innovayse.Hostpanel.Domain.Settings;
using Innovayse.Hostpanel.Shared.Models;
using Innovayse.Hostpanel.Shared.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Certificates.Events;

/// <summary>
/// Handles <see cref="ServiceTerminatedEvent"/> for a certificate service: an order that is not issued is cancelled at the
/// authority; a renewal still waiting for the client's request is withdrawn, which leaves the certificate it renews; an issued
/// certificate is revoked only when the operator's <see cref="CertificateSettingKeys.RevokeOnTermination"/>
/// setting is on (an empty setting follows <see cref="CertificateOptions.RevokeOnTermination"/>), because a revocation cannot be
/// undone and is often not refunded. A service without a certificate is left to the other handlers.
/// Delivered asynchronously.
/// </summary>
public sealed class CertificateServiceTerminatedHandler
{
    /// <summary>The reason the authority records.</summary>
    private const string Reason = "Service terminated";

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the authority account and the operator's revoke setting.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Tells whether the account is still served by a certificate plugin.</summary>
    private readonly ICertificateGatewayFactory _gateways;

    /// <summary>Cancels or revokes.</summary>
    private readonly CertificateRetirement _retirement;

    /// <summary>Whether termination revokes an issued certificate.</summary>
    private readonly IOptions<CertificateOptions> _options;

    /// <summary>The clock a withdrawn renewal request is dated by.</summary>
    private readonly IClock _clock;

    /// <summary>Logs what could not be done, for staff to finish by hand.</summary>
    private readonly ILogger<CertificateServiceTerminatedHandler> _logger;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">Reads the authority account.</param>
    /// <param name="gateways">Tells whether the account is still served by a certificate plugin.</param>
    /// <param name="retirement">Cancels or revokes.</param>
    /// <param name="options">Whether termination revokes an issued certificate.</param>
    /// <param name="clock">The clock a withdrawn renewal request is dated by.</param>
    /// <param name="logger">Logs what could not be done, for staff to finish by hand.</param>
    public CertificateServiceTerminatedHandler(
        IHostpanelDbContext context,
        IMessageBus bus,
        ICertificateGatewayFactory gateways,
        CertificateRetirement retirement,
        IOptions<CertificateOptions> options,
        IClock clock,
        ILogger<CertificateServiceTerminatedHandler> logger)
    {
        _context = context;
        _bus = bus;
        _gateways = gateways;
        _retirement = retirement;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Ends the certificate of a terminated service at the authority.</summary>
    /// <param name="evt">The domain event carrying the service identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the message has been handled.</returns>
    public async Task HandleAsync(ServiceTerminatedEvent evt, CancellationToken ct)
    {
        var order = await _context.CertificateOrders.FirstOrDefaultAsync(o => o.ServiceId == evt.ServiceId, ct);
        if (order is null)
        {
            return;
        }

        var server = await _bus.FindServerAsync(order.ServerId, ct);
        if (server is null || !_gateways.IsCertificateServer(server))
        {
            _logger.LogWarning("The certificate of terminated service {ServiceId} has no usable authority account; staff must end it by hand.", evt.ServiceId);
            return;
        }

        if (order.IsAwaitingRenewalRequest)
        {
            // Nothing was ordered for the renewal, so it is withdrawn at the host only; the certificate it renews is still valid at
            // the authority and follows the same rule as any issued certificate below.
            order.WithdrawRenewalRequest(_clock.UtcNow);
            await _context.SaveChangesAsync(ct);
        }
        else if (CertificateRetirement.IsCancellable(order))
        {
            var cancelled = await _retirement.CancelAsync(order, server, Reason, ct);
            if (cancelled.IsFailure)
            {
                _logger.LogWarning("Cancelling the certificate of terminated service {ServiceId} failed: {ErrorCode}.", evt.ServiceId, cancelled.ErrorCode);
            }

            return;
        }

        // An authority that cannot revoke leaves an issued certificate to run out: a termination only ever cancels there. A
        // certificate being reissued is still issued, so the same rule applies to it.
        if (order.Status is (CertificateOrderStatus.Issued or CertificateOrderStatus.Reissuing) && _gateways.CanRevoke(server) && await RevokesOnTerminationAsync(ct))
        {
            var revoked = await _retirement.RevokeAsync(order, server, Reason, ct);
            if (revoked.IsFailure)
            {
                _logger.LogWarning("Revoking the certificate of terminated service {ServiceId} failed: {ErrorCode}.", evt.ServiceId, revoked.ErrorCode);
            }
        }
    }

    /// <summary>Reads whether termination revokes an issued certificate: the operator's setting, else the configured default.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when an issued certificate is revoked.</returns>
    private async Task<bool> RevokesOnTerminationAsync(CancellationToken ct)
    {
        // The Admin module owns the settings, so the row is read through its query.
        var rows = await _bus.InvokeAsync<Result<IReadOnlyList<SettingDto>>>(
            new GetSettingValuesQuery([CertificateSettingKeys.RevokeOnTermination]), ct);
        var stored = rows.Value?.FirstOrDefault(row => row.Key == CertificateSettingKeys.RevokeOnTermination)?.Value;
        return CertificateSettingKeys.ReadRevokeOnTermination(stored, _options.Value.RevokeOnTermination);
    }
}
