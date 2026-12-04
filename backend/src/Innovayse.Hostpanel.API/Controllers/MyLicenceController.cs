using Innovayse.Hostpanel.API.Authorization;
using Innovayse.Hostpanel.Application.Provisioning.Commands.RebindMyLicence;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Queries.GetMyLicence;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Shared.Authorization;
using Innovayse.Hostpanel.Shared.Constants;
using Innovayse.Hostpanel.Shared.Controllers;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;

namespace Innovayse.Hostpanel.API.Controllers;

/// <summary>
/// Client portal endpoints for the licence behind one of the caller's services: reading it and moving it to another IP address or host
/// name. The licence key is never returned.
/// </summary>
/// <remarks>
/// No action here checks ownership, and none may: the rule lives in the client-facing <c>My*</c> handlers, which resolve the caller from
/// the credential themselves, so a service that belongs to somebody else and one that does not exist both answer 404 with
/// <c>SERVICE_NOT_FOUND</c>. Every action is a call to the licence vendor: a read shares the <see cref="RateLimitPolicies.Upstream"/> budget,
/// a rebind has its own, much tighter <see cref="RateLimitPolicies.LicenceRebind"/> budget per user.
/// </remarks>
[Route("api/me/services/{id:int}/licence")]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
public sealed class MyLicenceController : BaseApiController
{
    /// <summary>Wolverine bus every action dispatches through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the controller.</summary>
    /// <param name="bus">Wolverine bus every action dispatches through.</param>
    public MyLicenceController(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>Reads the caller's licence live from the vendor.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the licence; 400 with <c>VALIDATION_ERROR</c>, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_PROVISIONED</c> or
    /// <c>SERVICE_NO_SERVER_ASSIGNED</c>; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks
    /// <c>ViewProductsServices</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with
    /// <c>SERVICE_NOT_LICENCE</c> or a panel code; 429 when the rate limit is hit; 502 with <c>SERVICE_LICENCE_UPSTREAM_FAILED</c>,
    /// <c>PANEL_ACCESS_DENIED</c> or <c>PANEL_REFUSED</c>; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c>.
    /// </returns>
    [HttpGet]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [EnableRateLimiting(RateLimitPolicies.Upstream)]
    [ProducesResponseType(typeof(LicenceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<LicenceDto>>(new GetMyLicenceQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Moves the caller's licence to another IP address or host name.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="command">The new address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the licence as it is bound now; 400 with <c>VALIDATION_ERROR</c>, <c>LICENCE_BINDING_INVALID</c> or <c>SERVICE_NOT_ACTIVE</c>;
    /// 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>ViewModifyPasswords</c>; 404 with
    /// <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with <c>SERVICE_NOT_LICENCE</c>, <c>PANEL_ADDRESS_INVALID</c>,
    /// <c>PANEL_ADDRESS_TAKEN</c> or another panel code; 429 when the rate limit is hit; 502 with <c>SERVICE_LICENCE_UPSTREAM_FAILED</c>,
    /// <c>PANEL_ACCESS_DENIED</c> or <c>PANEL_REFUSED</c>; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c>.
    /// </returns>
    [HttpPost("rebind")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.LicenceRebind)]
    [ProducesResponseType(typeof(LicenceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RebindAsync(int id, [FromBody] RebindMyLicenceCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<LicenceDto>>(command with { ServiceId = id }, ct);
        return HandleResult(outcome);
    }
}
