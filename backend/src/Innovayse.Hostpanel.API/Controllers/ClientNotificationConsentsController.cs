using Innovayse.Hostpanel.API.Authorization;
using Innovayse.Hostpanel.Application.Notifications.Channels;
using Innovayse.Hostpanel.Application.Notifications.Channels.Commands.SetMyNotificationConsent;
using Innovayse.Hostpanel.Application.Notifications.Channels.Queries.GetMyNotificationConsents;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Shared.Authorization;
using Innovayse.Hostpanel.Shared.Controllers;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Innovayse.Hostpanel.API.Controllers;

/// <summary>
/// Client portal endpoints for the caller's consent to be reached by the notification channels (text messages to their
/// phone, say). Which account is never in the route or the body: each use case resolves the caller itself.
/// </summary>
[Route("api/clients/me/notification-consents")]
[Authorize(Policy = Policies.Client)]
[RequiresClientPermission(ClientPermission.ModifyMasterProfile)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
public sealed class ClientNotificationConsentsController : BaseApiController
{
    /// <summary>Wolverine bus every action dispatches through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the controller.</summary>
    /// <param name="bus">Wolverine bus every action dispatches through.</param>
    public ClientNotificationConsentsController(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>Returns the caller's answer for every kind of address, and which kinds a channel currently offers.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with one entry per kind; 401; 403 for a caller who is not a client or lacks the profile permission; 404 with <c>CLIENT_PROFILE_NOT_FOUND</c>; 429.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<MyNotificationConsentDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAsync(CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<MyNotificationConsentDto>>>(new GetMyNotificationConsentsQuery(), ct);
        return HandleResult(outcome);
    }

    /// <summary>Records the caller's answer for one kind of address; an opt-out stops every message not yet sent.</summary>
    /// <param name="command">The kind of address and the answer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with every entry after the change; 400 with <c>VALIDATION_ERROR</c>; 401; 403; 404 with <c>CLIENT_PROFILE_NOT_FOUND</c>; 429.</returns>
    [HttpPut]
    [ProducesResponseType(typeof(IReadOnlyList<MyNotificationConsentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SetAsync([FromBody] SetMyNotificationConsentCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<MyNotificationConsentDto>>>(command, ct);
        return HandleResult(outcome);
    }
}
