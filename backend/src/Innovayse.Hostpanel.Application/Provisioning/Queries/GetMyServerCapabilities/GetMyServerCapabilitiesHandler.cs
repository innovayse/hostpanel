using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.GetMyServerCapabilities;

/// <summary>
/// Tells the calling client what they may do with the virtual server behind one of their own services, refusing every service that is
/// not theirs.
/// </summary>
/// <remarks>
/// The portal asks this for every service it shows, so a service that is not an active virtual server is an ordinary answer (no card,
/// no action), not a refusal. The platform is not asked: what is offered follows from the plugin's declared capabilities and the
/// service's state, and an operation the platform cannot do is refused when it is tried.
/// </remarks>
public sealed class GetMyServerCapabilitiesHandler
{
    /// <summary>The rule that says a client may only reach their own services.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Finds the virtual server of the service and refuses a service that has none to act on.</summary>
    private readonly VirtualServerTargetResolver _targets;

    /// <summary>Tells whether the plugin that serves the platform declares the console capability.</summary>
    private readonly ServiceProvisioningRouter _router;

    /// <summary>Initializes a new instance of <see cref="GetMyServerCapabilitiesHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only reach their own services.</param>
    /// <param name="targets">Finds the virtual server of the service and refuses a service that has none to act on.</param>
    /// <param name="router">Tells whether the plugin that serves the platform declares the console capability.</param>
    public GetMyServerCapabilitiesHandler(IServiceOwnership ownership, VirtualServerTargetResolver targets, ServiceProvisioningRouter router)
    {
        _ownership = ownership;
        _targets = targets;
        _router = router;
    }

    /// <summary>Handles <see cref="GetMyServerCapabilitiesQuery"/>.</summary>
    /// <param name="query">The query. It names no account: this acts on the caller's own service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The capabilities (none for a service that is not an active virtual server), or <c>SERVICE_NOT_FOUND</c> when the service is not
    /// the caller's, when no such service exists, or when the caller has no client record.
    /// </returns>
    /// <exception cref="UnauthorizedAccessException">Thrown when the request carries no subject.</exception>
    public async Task<Result<VirtualServerCapabilitiesDto>> HandleAsync(GetMyServerCapabilitiesQuery query, CancellationToken ct)
    {
        var ownership = await _ownership.RequireOwnedByCallerAsync(query.ServiceId, ct);
        if (ownership.IsFailure)
        {
            return Result<VirtualServerCapabilitiesDto>.FailureCode(ownership.ErrorCode!);
        }

        var target = await _targets.ResolveAsync(query.ServiceId, ct);
        if (target.IsFailure)
        {
            return Result<VirtualServerCapabilitiesDto>.Success(VirtualServerCapabilitiesDto.None);
        }

        List<VirtualServerAction> actions =
        [
            VirtualServerAction.Start,
            VirtualServerAction.Stop,
            VirtualServerAction.Reboot,
            VirtualServerAction.Rebuild,
            VirtualServerAction.ResetRootPassword,
            VirtualServerAction.Usage,
        ];
        if (_router.SupportsConsole(target.Value!.Server))
        {
            actions.Add(VirtualServerAction.Console);
        }

        return Result<VirtualServerCapabilitiesDto>.Success(new VirtualServerCapabilitiesDto(true, actions));
    }
}
