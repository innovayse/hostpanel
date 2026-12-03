using Innovayse.Hostpanel.API.Authorization;
using Innovayse.Hostpanel.API.Extensions;
using Innovayse.Hostpanel.API.Responses;
using Innovayse.Hostpanel.Application.Provisioning.Commands.CreateMyServerConsole;
using Innovayse.Hostpanel.Application.Provisioning.Commands.RebuildMyServer;
using Innovayse.Hostpanel.Application.Provisioning.Commands.ResetMyServerRootPassword;
using Innovayse.Hostpanel.Application.Provisioning.Commands.RunMyServerPowerAction;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Queries.GetMyServerCapabilities;
using Innovayse.Hostpanel.Application.Provisioning.Queries.GetMyServerUsage;
using Innovayse.Hostpanel.Application.Provisioning.Queries.ListMyServerImages;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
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
/// Client portal endpoints for the virtual server behind one of the caller's services: what they may do with it, its usage, the power
/// actions, a rebuild, a root password reset and a web console. Every action behind the client portal policy may also answer 503 with
/// <c>IDENTITY_PLUGIN_UNAVAILABLE</c> (and <c>Retry-After</c>) when the enabled identity plugin cannot say which account the caller
/// acts for; the convention <c>IdentityPluginUnavailableConvention</c> declares it once in the generated document.
/// </summary>
/// <remarks>
/// <para>
/// No action here checks ownership, and none may: the rule lives in the client-facing <c>My*</c> handlers, which resolve the caller
/// from the credential themselves. Every action takes the service id off the route and dispatches a message implementing
/// <see cref="Innovayse.Hostpanel.Application.Common.Interfaces.ICallerScopedServiceMessage"/>, so a service that belongs to somebody
/// else, a service that does not exist and a caller with no client record all answer 404 with <c>SERVICE_NOT_FOUND</c> and the same
/// sentence.
/// </para>
/// <para>
/// Every action shares the <see cref="RateLimitPolicies.VirtualServer"/> budget, because each one is a call to the virtual server
/// platform. Reads need <see cref="ClientPermission.ViewProductsServices"/>; every action that changes the server or issues a
/// credential needs <see cref="ClientPermission.ViewModifyPasswords"/>. The answers that hold a secret (a root password, a console
/// address) are marked <c>Cache-Control: no-store</c>.
/// </para>
/// </remarks>
[Route("api/me/services/{id:int}/server")]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
public sealed class MyServerController : BaseApiController
{
    /// <summary>Wolverine bus every action dispatches through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the controller.</summary>
    /// <param name="bus">Wolverine bus every action dispatches through.</param>
    public MyServerController(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>Tells what the caller may do with the virtual server behind one of their services.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the capabilities, which are empty for a service that is not an active virtual server; 400 with <c>VALIDATION_ERROR</c>
    /// for a non-positive id; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks
    /// <c>ViewProductsServices</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 429 when the rate limit is
    /// hit.
    /// </returns>
    [HttpGet("capabilities")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [EnableRateLimiting(RateLimitPolicies.VirtualServer)]
    [ProducesResponseType(typeof(VirtualServerCapabilitiesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> GetCapabilitiesAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<VirtualServerCapabilitiesDto>>(new GetMyServerCapabilitiesQuery(id), ct);
        return HandleResult(outcome, capabilities => Ok(capabilities.ToResponse()));
    }

    /// <summary>Reads the live state and resource use of the caller's virtual server.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the reading, where a figure the platform does not report is <c>null</c>; 400 with <c>VALIDATION_ERROR</c>,
    /// <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_PROVISIONED</c>, <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or
    /// <c>SERVICE_NO_SERVER_ASSIGNED</c>; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks
    /// <c>ViewProductsServices</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with
    /// <c>SERVICE_NOT_VIRTUAL_SERVER</c> or a panel code (<c>PANEL_ACCOUNT_NOT_FOUND</c>, <c>PANEL_OPERATION_NOT_SUPPORTED</c> or
    /// <c>PANEL_PLUGIN_CONFLICT</c>); 429 when the rate limit is hit; 502 with <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>,
    /// <c>PANEL_ACCESS_DENIED</c> or <c>PANEL_REFUSED</c>; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin is switched off or
    /// not configured.
    /// </returns>
    [HttpGet("usage")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [EnableRateLimiting(RateLimitPolicies.VirtualServer)]
    [ProducesResponseType(typeof(VirtualServerUsageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetUsageAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<VirtualServerUsageDto>>(new GetMyServerUsageQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Lists the images the caller's virtual server can be rebuilt from.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the images; 400 with <c>VALIDATION_ERROR</c>, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_PROVISIONED</c>,
    /// <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or <c>SERVICE_NO_SERVER_ASSIGNED</c>; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>ViewProductsServices</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the
    /// service is not the caller's; 409 with <c>SERVICE_NOT_VIRTUAL_SERVER</c> or a panel code (<c>PANEL_OPERATION_NOT_SUPPORTED</c>
    /// or <c>PANEL_PLUGIN_CONFLICT</c>); 429 when the rate limit is hit; 502 with <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>,
    /// <c>PANEL_ACCESS_DENIED</c> or <c>PANEL_REFUSED</c>; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin is switched off or
    /// not configured.
    /// </returns>
    [HttpGet("images")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [EnableRateLimiting(RateLimitPolicies.VirtualServer)]
    [ProducesResponseType(typeof(IReadOnlyList<VirtualServerImageDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListImagesAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<VirtualServerImageDto>>>(new ListMyServerImagesQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Powers the caller's virtual server on.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>See <see cref="RunPowerActionAsync"/>.</returns>
    [HttpPost("start")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.VirtualServer)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> StartAsync(int id, CancellationToken ct)
    {
        return RunPowerActionAsync(id, VirtualServerPowerAction.Start, ct);
    }

    /// <summary>Powers the caller's virtual server off.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>See <see cref="RunPowerActionAsync"/>.</returns>
    [HttpPost("stop")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.VirtualServer)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> StopAsync(int id, CancellationToken ct)
    {
        return RunPowerActionAsync(id, VirtualServerPowerAction.Stop, ct);
    }

    /// <summary>
    /// Cuts the power of the caller's virtual server at once, without a guest shutdown. Refused with <c>PANEL_OPERATION_NOT_SUPPORTED</c>
    /// unless the plugin supports it and the product allows its clients to.
    /// </summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>See <see cref="RunPowerActionAsync"/>.</returns>
    [HttpPost("force-power-off")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.VirtualServer)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> ForcePowerOffAsync(int id, CancellationToken ct)
    {
        return RunPowerActionAsync(id, VirtualServerPowerAction.ForcePowerOff, ct);
    }

    /// <summary>Restarts the caller's virtual server.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>See <see cref="RunPowerActionAsync"/>.</returns>
    [HttpPost("reboot")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.VirtualServer)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public Task<IActionResult> RebootAsync(int id, CancellationToken ct)
    {
        return RunPowerActionAsync(id, VirtualServerPowerAction.Reboot, ct);
    }

    /// <summary>Reinstalls the caller's virtual server from an image, which erases its disk.</summary>
    /// <param name="id">Client service primary key; wins over any id in the body.</param>
    /// <param name="command">The image to install. No server, account or password is accepted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the new root password, marked <c>Cache-Control: no-store</c>; 400 with <c>VALIDATION_ERROR</c>,
    /// <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_PROVISIONED</c>, <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or
    /// <c>SERVICE_NO_SERVER_ASSIGNED</c>; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks
    /// <c>ViewModifyPasswords</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with
    /// <c>SERVICE_NOT_VIRTUAL_SERVER</c>, <c>SERVICE_WIPE_ALREADY_RUNNING</c>, <c>PANEL_IMAGE_UNKNOWN</c> or a panel code
    /// (<c>PANEL_ACCOUNT_NOT_FOUND</c>, <c>PANEL_PASSWORD_REJECTED</c>, <c>PANEL_LIMIT_REACHED</c>, <c>PANEL_OPERATION_NOT_SUPPORTED</c> or
    /// <c>PANEL_PLUGIN_CONFLICT</c>); 429 when the <c>service-wipe</c> rate limit is hit; 502 with <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>,
    /// <c>PANEL_ACCESS_DENIED</c> or <c>PANEL_REFUSED</c>; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin is switched off or
    /// not configured.
    /// </returns>
    [HttpPost("rebuild")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.ServiceWipe)]
    [ProducesResponseType(typeof(VirtualServerPasswordDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RebuildAsync(int id, [FromBody] RebuildMyServerCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<VirtualServerPasswordDto>>(command with { ServiceId = id }, ct);
        return HandleSecret(outcome);
    }

    /// <summary>Sets a new root password on the caller's virtual server and answers it once.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the new root password, marked <c>Cache-Control: no-store</c>; 400 with <c>VALIDATION_ERROR</c>,
    /// <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_PROVISIONED</c>, <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or
    /// <c>SERVICE_NO_SERVER_ASSIGNED</c>; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks
    /// <c>ViewModifyPasswords</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with
    /// <c>SERVICE_NOT_VIRTUAL_SERVER</c> or a panel code (<c>PANEL_ACCOUNT_NOT_FOUND</c>, <c>PANEL_PASSWORD_REJECTED</c>,
    /// <c>PANEL_OPERATION_NOT_SUPPORTED</c> or <c>PANEL_PLUGIN_CONFLICT</c>); 429 when the rate limit is hit; 502 with
    /// <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>, <c>PANEL_ACCESS_DENIED</c> or <c>PANEL_REFUSED</c>; 503 with
    /// <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin is switched off or not configured.
    /// </returns>
    [HttpPost("root-password")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.VirtualServer)]
    [ProducesResponseType(typeof(VirtualServerPasswordDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ResetRootPasswordAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<VirtualServerPasswordDto>>(new ResetMyServerRootPasswordCommand(id), ct);
        return HandleSecret(outcome);
    }

    /// <summary>Opens a web console session on the caller's virtual server and answers its address once.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the console address and when it expires, marked <c>Cache-Control: no-store</c>; 400 with <c>VALIDATION_ERROR</c>,
    /// <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_PROVISIONED</c>, <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or
    /// <c>SERVICE_NO_SERVER_ASSIGNED</c>; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks
    /// <c>ViewModifyPasswords</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with
    /// <c>SERVICE_NOT_VIRTUAL_SERVER</c> or a panel code (<c>PANEL_ACCOUNT_NOT_FOUND</c>, <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the
    /// platform has no console, or <c>PANEL_PLUGIN_CONFLICT</c>); 429 when the rate limit is hit; 502 with
    /// <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c> (also when the platform answers an address the host will not hand on),
    /// <c>PANEL_ACCESS_DENIED</c> or <c>PANEL_REFUSED</c>; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin is switched off or
    /// not configured.
    /// </returns>
    [HttpPost("console")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.VirtualServer)]
    [ProducesResponseType(typeof(VirtualServerConsoleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CreateConsoleAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<VirtualServerConsoleDto>>(new CreateMyServerConsoleCommand(id), ct);
        return HandleSecret(outcome);
    }

    /// <summary>Dispatches the one power command the start, stop and reboot routes share.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="action">The power action the route stands for.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 204 on success, also when the server is already in the wanted state; 400 with <c>VALIDATION_ERROR</c>,
    /// <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_PROVISIONED</c>, <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or
    /// <c>SERVICE_NO_SERVER_ASSIGNED</c>; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks
    /// <c>ViewModifyPasswords</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with
    /// <c>SERVICE_NOT_VIRTUAL_SERVER</c> or a panel code (<c>PANEL_ACCOUNT_NOT_FOUND</c>, <c>PANEL_OPERATION_NOT_SUPPORTED</c> or
    /// <c>PANEL_PLUGIN_CONFLICT</c>); 429 when the rate limit is hit; 502 with <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>,
    /// <c>PANEL_ACCESS_DENIED</c> or <c>PANEL_REFUSED</c>; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin is switched off or
    /// not configured.
    /// </returns>
    private async Task<IActionResult> RunPowerActionAsync(int id, VirtualServerPowerAction action, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(new RunMyServerPowerActionCommand(id, action), ct);
        return HandleResult(outcome);
    }
}
