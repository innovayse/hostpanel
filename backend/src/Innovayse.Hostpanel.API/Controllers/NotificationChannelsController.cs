using Innovayse.Hostpanel.Application.Notifications.Channels;
using Innovayse.Hostpanel.Application.Notifications.Channels.Commands.RetryNotificationDelivery;
using Innovayse.Hostpanel.Application.Notifications.Channels.Commands.TestNotificationChannel;
using Innovayse.Hostpanel.Application.Notifications.Channels.Commands.UpdateNotificationChannel;
using Innovayse.Hostpanel.Application.Notifications.Channels.Queries.GetNotificationChannels;
using Innovayse.Hostpanel.Application.Notifications.Channels.Queries.ListNotificationDeliveries;
using Innovayse.Hostpanel.Shared.Authorization;
using Innovayse.Hostpanel.Shared.Controllers;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Innovayse.Hostpanel.API.Controllers;

/// <summary>Admin endpoints for the notification channels: which events each channel plugin receives, its language, and a test message.</summary>
[Route("api/admin/notification-channels")]
[Authorize(Policy = Policies.Admin)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
public sealed class NotificationChannelsController : BaseApiController
{
    /// <summary>Wolverine bus every action dispatches through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the controller.</summary>
    /// <param name="bus">Wolverine bus every action dispatches through.</param>
    public NotificationChannelsController(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>Returns the event kinds, the languages and every installed channel with what staff chose for it.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the channels; 401 without a session; 403 for a caller who is not an administrator; 429 when the rate limit is hit.</returns>
    [HttpGet]
    [ProducesResponseType(typeof(NotificationChannelsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAsync(CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<NotificationChannelsDto>>(new GetNotificationChannelsQuery(), ct);
        return HandleResult(outcome);
    }

    /// <summary>Saves which event kinds a channel receives and the language of its messages.</summary>
    /// <param name="pluginId">The channel plugin id.</param>
    /// <param name="command">The choice.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 204 when saved; 400 with <c>VALIDATION_ERROR</c> for an unknown language or kind; 401; 403; 404 with
    /// <c>NOTIFICATION_CHANNEL_NOT_FOUND</c> when no installed channel has the id; 429.
    /// </returns>
    [HttpPut("{pluginId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateAsync(string pluginId, [FromBody] UpdateNotificationChannelCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(command with { PluginId = pluginId }, ct);
        return HandleResult(outcome);
    }

    /// <summary>Sends one test message through a channel now.</summary>
    /// <param name="pluginId">The channel plugin id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with what became of the message (a channel failure is an outcome, not an error); 401; 403; 404 with
    /// <c>NOTIFICATION_CHANNEL_NOT_FOUND</c>; 429.
    /// </returns>
    [HttpPost("{pluginId}/test")]
    [ProducesResponseType(typeof(NotificationTestResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> TestAsync(string pluginId, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<NotificationTestResultDto>>(new TestNotificationChannelCommand(pluginId), ct);
        return HandleResult(outcome);
    }

    /// <summary>Returns one page of the delivery history, newest first, optionally for one channel and one status.</summary>
    /// <param name="query">The page and the filters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the page (a website enquiry's text is never included); 400 with <c>VALIDATION_ERROR</c> for a bad page or
    /// filter; 401; 403; 429.
    /// </returns>
    [HttpGet("deliveries")]
    [ProducesResponseType(typeof(PaginatedList<NotificationDeliveryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListDeliveriesAsync([FromQuery] ListNotificationDeliveriesQuery query, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<PaginatedList<NotificationDeliveryDto>>>(query, ct);
        return HandleResult(outcome);
    }

    /// <summary>Puts a failed delivery back in the queue with a fresh set of attempts; recorded in the activity log.</summary>
    /// <param name="deliveryId">The delivery id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 204 when queued; 400 with <c>VALIDATION_ERROR</c>; 401; 403; 404 with <c>NOTIFICATION_DELIVERY_NOT_FOUND</c>; 409 with
    /// <c>NOTIFICATION_DELIVERY_RETRY_CONFLICT</c> when it is not failed; 429.
    /// </returns>
    [HttpPost("deliveries/{deliveryId:int}/retry")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RetryDeliveryAsync(int deliveryId, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(new RetryNotificationDeliveryCommand(deliveryId), ct);
        return HandleResult(outcome);
    }
}
