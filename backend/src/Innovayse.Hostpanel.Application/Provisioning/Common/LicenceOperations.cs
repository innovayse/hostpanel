using Hostpanel.Sdk.Plugins.Licences;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// The two things staff and the owning client do with an issued licence: read it and move it to another address. Shared by the admin and
/// the client portal use cases, which differ only in who may ask. The licence key is never read, stored or returned.
/// </summary>
public sealed class LicenceOperations
{
    /// <summary>Finds the licence of a service and refuses a service it does not apply to.</summary>
    private readonly LicenceTargetResolver _targets;

    /// <summary>Creates the gateway for the service's reseller account.</summary>
    private readonly ILicenceGatewayFactory _gateways;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Records a refused or failed vendor call without putting its detail on the wire.</summary>
    private readonly ILogger<LicenceOperations> _logger;

    /// <summary>Initializes a new instance of the <see cref="LicenceOperations"/> class.</summary>
    /// <param name="targets">Finds the licence of a service and refuses a service it does not apply to.</param>
    /// <param name="gateways">Creates the gateway for the service's reseller account.</param>
    /// <param name="context">The module's data context.</param>
    /// <param name="logger">Records a refused or failed vendor call without putting its detail on the wire.</param>
    public LicenceOperations(
        LicenceTargetResolver targets, ILicenceGatewayFactory gateways, IHostpanelDbContext context, ILogger<LicenceOperations> logger)
    {
        _targets = targets;
        _gateways = gateways;
        _context = context;
        _logger = logger;
    }

    /// <summary>Reads the licence of a service live from the vendor.</summary>
    /// <param name="serviceId">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence, a resolver code, a panel code the vendor refused with, or <c>SERVICE_LICENCE_UPSTREAM_FAILED</c>.</returns>
    public async Task<Result<LicenceDto>> GetAsync(int serviceId, CancellationToken ct)
    {
        var target = await _targets.ResolveAsync(serviceId, requireActive: false, ct);
        if (target.IsFailure)
        {
            return Result<LicenceDto>.FailureCode(target.ErrorCode!);
        }

        var licence = target.Value!;
        var read = await PanelCall.RunAsync(
            () => _gateways.CreateFor(licence.Server).GetAsync(new LicenceOrder(licence.ServiceId, licence.ProvisioningRef), ct),
            _logger, "Reading a licence", licence.ServiceId, licence.Server.Id, ct, HostpanelErrorCodes.SERVICE_LICENCE_UPSTREAM_FAILED);
        return read.IsFailure ? Result<LicenceDto>.FailureCode(read.ErrorCode!) : Result<LicenceDto>.Success(ToDto(read.Value!));
    }

    /// <summary>Moves the licence of an Active service to another address and stores the vendor's new reference.</summary>
    /// <param name="serviceId">The service.</param>
    /// <param name="binding">The address as the caller typed it; validated here with the validator the plugins share.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The licence as it is bound now, <c>LICENCE_BINDING_INVALID</c> for an address no licence can have, a resolver code, a panel code the
    /// vendor refused with (<c>PANEL_ADDRESS_INVALID</c>, <c>PANEL_ADDRESS_TAKEN</c>), or <c>SERVICE_LICENCE_UPSTREAM_FAILED</c>.
    /// </returns>
    public async Task<Result<LicenceDto>> RebindAsync(int serviceId, string? binding, CancellationToken ct)
    {
        if (!LicenceBinding.TryParse(binding, out var parsed))
        {
            return Result<LicenceDto>.FailureCode(HostpanelErrorCodes.LICENCE_BINDING_INVALID);
        }

        var target = await _targets.ResolveAsync(serviceId, requireActive: true, ct);
        if (target.IsFailure)
        {
            return Result<LicenceDto>.FailureCode(target.ErrorCode!);
        }

        var licence = target.Value!;
        var service = await _context.ClientServices.FirstOrDefaultAsync(s => s.Id == licence.ServiceId, ct);
        if (service is null)
        {
            return Result<LicenceDto>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        // The reference is stored before the vendor is called, so every retry sends the same one.
        var reference = service.EnsureLicenceReference();
        await _context.SaveChangesAsync(ct);

        var moved = await PanelCall.RunAsync(
            () => _gateways.CreateFor(licence.Server).RebindAsync(
                new LicenceRebindOrder(licence.ServiceId, licence.ProvisioningRef, licence.VendorProductId, parsed.Value, reference), ct),
            _logger, "Rebinding a licence", licence.ServiceId, licence.Server.Id, ct, HostpanelErrorCodes.SERVICE_LICENCE_UPSTREAM_FAILED,
            HostpanelErrorCodes.LICENCE_BINDING_INVALID);
        if (moved.IsFailure)
        {
            return Result<LicenceDto>.FailureCode(moved.ErrorCode!);
        }

        // The vendor may answer a new reference for the moved licence; every later call must name it.
        var info = moved.Value!;
        service.RecordLicenceBinding(info.Binding);
        service.RecordLicenceProvisioningRef(info.ProvisioningRef);
        await _context.SaveChangesAsync(ct);

        return Result<LicenceDto>.Success(ToDto(info));
    }

    /// <summary>Maps the vendor's licence onto what staff and the client see.</summary>
    /// <param name="info">The licence the vendor reported.</param>
    /// <returns>The licence, without a key.</returns>
    private static LicenceDto ToDto(LicenceInfo info)
    {
        return new LicenceDto(info.ProductId, info.Binding, info.BindingType, info.State, info.ExpiresAt);
    }
}
