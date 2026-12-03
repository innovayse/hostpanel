using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Common;
using Innovayse.Hostpanel.Application.Products.Queries.GetProductsByIds;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Domain.Services.Events;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.ProvisionLicence;

/// <summary>
/// Issues the licence of a pending licence service and activates it. The one place a licence is bought, for the order flow, the retry
/// and the staff route alike.
/// </summary>
/// <remarks>
/// Safe to retry and fail-safe. The stable reference is saved before the vendor is called, so a retry sends the same one and the
/// plugin finds the licence an earlier attempt bought instead of buying another. A vendor that cannot be reached, throws, times out or is
/// still issuing the licence leaves the service Pending; it is activated only on an Active licence for the very address the service holds.
/// </remarks>
public sealed class ProvisionLicenceHandler
{
    /// <summary>
    /// The codes of an attempt that names no pending service, or that was not started because another attempt holds the service:
    /// there is nothing to record on it.
    /// </summary>
    private static readonly HashSet<string> NoServiceCodes = new(StringComparer.Ordinal)
    {
        HostpanelErrorCodes.SERVICE_NOT_FOUND,
        HostpanelErrorCodes.SERVICE_NOT_PENDING,
        HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING,
    };

    /// <summary>
    /// The codes of a failure the next attempt may cure by itself: the group has no account with room yet, or the vendor is still
    /// working, did not answer, or failed.
    /// </summary>
    private static readonly HashSet<string> TransientCodes = new(StringComparer.Ordinal)
    {
        HostpanelErrorCodes.NO_ELIGIBLE_SERVER,
        HostpanelErrorCodes.PROVISIONING_PENDING,
        HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN,
        HostpanelErrorCodes.PROVISIONING_UPSTREAM_FAILED,
    };

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The bus the product and the client are read through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the gateway for the selected reseller account and lists the modules a licence can be ordered on.</summary>
    private readonly ILicenceGatewayFactory _gateways;

    /// <summary>Selects a reseller account from the product's server group.</summary>
    private readonly IServerSelector _serverSelector;

    /// <summary>Logs a vendor failure without putting its detail on the wire.</summary>
    private readonly ILogger<ProvisionLicenceHandler> _logger;

    /// <summary>Reads the current moment.</summary>
    private readonly IClock _clock;

    /// <summary>Keeps a second purchase of the same licence from running while one is in flight.</summary>
    private readonly ServiceLifecycleGuard _lifecycle;

    /// <summary>Initializes a new instance of the <see cref="ProvisionLicenceHandler"/> class.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">The bus the product and the client are read through.</param>
    /// <param name="gateways">Creates the gateway for the selected reseller account and lists the modules a licence can be ordered on.</param>
    /// <param name="serverSelector">Selects a reseller account from the product's server group.</param>
    /// <param name="logger">Logs a vendor failure without putting its detail on the wire.</param>
    /// <param name="clock">Reads the current moment.</param>
    /// <param name="lifecycle">Keeps a second purchase of the same licence from running while one is in flight.</param>
    public ProvisionLicenceHandler(
        IHostpanelDbContext context,
        IMessageBus bus,
        ILicenceGatewayFactory gateways,
        IServerSelector serverSelector,
        ILogger<ProvisionLicenceHandler> logger,
        IClock clock,
        ServiceLifecycleGuard lifecycle)
    {
        _context = context;
        _bus = bus;
        _gateways = gateways;
        _serverSelector = serverSelector;
        _logger = logger;
        _clock = clock;
        _lifecycle = lifecycle;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The service to provision.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success when the service is Active; <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_PENDING</c>, <c>SERVICE_NOT_LICENCE</c>,
    /// <c>LICENCE_PRODUCT_MISSING</c>, <c>PRODUCT_SERVER_GROUP_REQUIRED</c>, <c>LICENCE_BINDING_INVALID</c> or
    /// <c>PROVISIONING_PINNED_SERVER_MISSING</c> (the reseller account an earlier attempt pinned is gone) when the service cannot be
    /// provisioned without staff; <c>NO_ELIGIBLE_SERVER</c> when no account is pinned yet and the group has none with room (retried); <c>PROVISIONING_PENDING</c> or <c>PROVISIONING_OUTCOME_UNKNOWN</c> when the vendor has
    /// not finished or could not answer (the service stays Pending and the call is to be retried); <c>PROVISIONING_ACCOUNT_CONFLICT</c>
    /// when the vendor's licence is bound to another address; <c>PROVISIONING_UPSTREAM_FAILED</c> or the vendor's own refusal code;
    /// <c>SERVICE_LIFECYCLE_ALREADY_RUNNING</c> when another attempt for the service is in flight (nothing is sent or recorded).
    /// </returns>
    /// <remarks>
    /// A failure only staff can cure (anything but the transient codes in <see cref="TransientCodes"/>) is recorded on the service
    /// (<see cref="Innovayse.Hostpanel.Domain.Services.ClientService.ProvisioningFailureCode"/>) and raises <see cref="ServiceProvisioningFailedEvent"/>, so the
    /// automatic retry leaves the service alone; a transient failure clears that record, and a success clears it by activating the service.
    /// </remarks>
    public async Task<Result> HandleAsync(ProvisionLicenceCommand cmd, CancellationToken ct)
    {
        // The order flow, the retry and the staff route may all start an attempt at once: only one reaches the vendor.
        var result = await _lifecycle.RunAsync(
            cmd.ServiceId,
            () => ProvisionAsync(cmd, ct),
            Result.FailureCode(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING),
            ct);
        if (result.IsFailure && result.ErrorCode is { } code && !NoServiceCodes.Contains(code))
        {
            await RecordFailureAsync(cmd.ServiceId, code, ct);
        }

        return result;
    }

    /// <summary>
    /// Records how a failed attempt ended on the service: a code only staff can cure is stored and announced, a transient one clears
    /// what an earlier attempt stored so the automatic retry takes the service up again.
    /// </summary>
    /// <param name="serviceId">The service, which exists and is Pending.</param>
    /// <param name="errorCode">The failure's error code.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the record is saved and the event is handed to the bus.</returns>
    private async Task RecordFailureAsync(int serviceId, string errorCode, CancellationToken ct)
    {
        var service = await _context.ClientServices.FirstAsync(s => s.Id == serviceId, ct);
        if (TransientCodes.Contains(errorCode))
        {
            if (service.ProvisioningFailureCode is not null)
            {
                service.ClearProvisioningFailure();
                await _context.SaveChangesAsync(ct);
            }

            return;
        }

        service.MarkProvisioningFailed(errorCode);
        await _context.SaveChangesAsync(ct);
        await _bus.PublishAsync(new ServiceProvisioningFailedEvent(service.Id, service.ClientId, errorCode) { OccurredAt = _clock.UtcNow });
    }

    /// <summary>Provisions the service; see <see cref="HandleAsync"/> for the outcomes.</summary>
    /// <param name="cmd">The service to provision.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The outcome.</returns>
    private async Task<Result> ProvisionAsync(ProvisionLicenceCommand cmd, CancellationToken ct)
    {
        var service = await _context.ClientServices.FirstOrDefaultAsync(s => s.Id == cmd.ServiceId, ct);
        if (service is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        if (service.Status is not ServiceStatus.Pending)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_PENDING);
        }

        var products = await _bus.InvokeAsync<Result<IReadOnlyList<ProductDto>>>(new GetProductsByIdsQuery([service.ProductId]), ct);
        var product = products.Value?.FirstOrDefault();
        if (product is null || product.Type is not ProductType.Licence)
        {
            return Result.FailureCode(HostpanelErrorCodes.SERVICE_NOT_LICENCE);
        }

        if (string.IsNullOrWhiteSpace(product.LicenceProductId))
        {
            return Result.FailureCode(HostpanelErrorCodes.LICENCE_PRODUCT_MISSING);
        }

        if (product.ServerGroupId is not { } groupId)
        {
            return Result.FailureCode(HostpanelErrorCodes.PRODUCT_SERVER_GROUP_REQUIRED);
        }

        // The stored address was normalised when the order was placed; a service without a valid one has nothing to bind a licence to.
        if (!LicenceBinding.TryParse(service.LicenceBinding, out var binding))
        {
            return Result.FailureCode(HostpanelErrorCodes.LICENCE_BINDING_INVALID);
        }

        // An earlier attempt pinned its reseller account: the licence it may have bought lives there, so the retry goes back to it and
        // never selects another account, where the same reference would not be found and a second licence would be bought.
        // A pinned account that is gone cannot come back by itself (only staff can restore it or move the service), while a group with
        // no room yet is a capacity gap the next attempt may find filled.
        ServerConnectionDto? server;
        if (service.ServerId is { } pinnedId)
        {
            server = await _bus.FindServerAsync(pinnedId, ct);
            if (server is null)
            {
                return Result.FailureCode(HostpanelErrorCodes.PROVISIONING_PINNED_SERVER_MISSING);
            }
        }
        else
        {
            server = await _serverSelector.SelectFromGroupAsync(groupId, await _gateways.SupportedModulesAsync(ct), ct);
            if (server is null)
            {
                return Result.FailureCode(HostpanelErrorCodes.NO_ELIGIBLE_SERVER);
            }

            service.PinServer(server.Id);
        }

        // Saved with the pinned account before the vendor is called: if the answer is lost after the vendor bought the licence, the
        // retry must send the same reference to the same account so the plugin finds that licence instead of buying a second one. Two
        // attempts racing on a service without a reference (the order flow and the retry) cannot both send their own: the service's
        // xmin token makes the second save fail before its call.
        var reference = service.EnsureLicenceReference();
        await _context.SaveChangesAsync(ct);

        var client = await _bus.GetRequiredClientBriefAsync(service.ClientId, withEmail: true, ct);
        var order = new LicenceIssueOrder(
            service.Id, product.LicenceProductId, binding.Value, reference, client.Id, client.Email, $"{client.FirstName} {client.LastName}".Trim());

        // A vendor that cannot be reached is not a refusal: PROVISIONING_OUTCOME_UNKNOWN keeps the service Pending for the retry.
        var call = await PanelCall.RunAsync(
            () => _gateways.CreateFor(server).IssueAsync(order, ct),
            _logger, "Issuing a licence", service.Id, server.Id, ct, HostpanelErrorCodes.PROVISIONING_UPSTREAM_FAILED,
            HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN, HostpanelErrorCodes.LICENCE_BINDING_INVALID);
        if (call.IsFailure)
        {
            return Result.FailureCode(call.ErrorCode!);
        }

        var result = call.Value!;
        if (result.Outcome is ProvisioningOutcome.Refused)
        {
            _logger.LogWarning("Issuing the licence of service {ServiceId} on server {ServerId} was refused.", service.Id, server.Id);
            return Result.FailureCode(HostpanelErrorCodes.PROVISIONING_UPSTREAM_FAILED);
        }

        if (result.Outcome is ProvisioningOutcome.Pending)
        {
            _logger.LogInformation("The licence of service {ServiceId} on server {ServerId} is still being issued.", service.Id, server.Id);
            return Result.FailureCode(HostpanelErrorCodes.PROVISIONING_PENDING);
        }

        if (result.Outcome is ProvisioningOutcome.AlreadyExists
            && !string.Equals(result.ExistingAccountDomain, binding.Value, StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogError(
                "Issuing the licence of service {ServiceId} on server {ServerId} met a licence bound to another address; staff attention needed.",
                service.Id, server.Id);
            return Result.FailureCode(HostpanelErrorCodes.PROVISIONING_ACCOUNT_CONFLICT);
        }

        if (string.IsNullOrWhiteSpace(result.ProvisioningRef))
        {
            _logger.LogWarning("Issuing the licence of service {ServiceId} on server {ServerId} answered no reference.", service.Id, server.Id);
            return Result.FailureCode(HostpanelErrorCodes.PROVISIONING_UPSTREAM_FAILED);
        }

        // Activated on the server the licence was bought from, so suspend, unsuspend and cancel can always find it again.
        var now = _clock.UtcNow;
        service.ActivateOn(server.Id, result.ProvisioningRef, now, now);
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
