using Innovayse.Hostpanel.Application.Billing.Commands.RetryAccountingEvent;
using Innovayse.Hostpanel.Application.Billing.Queries.ListFailedAccountingEvents;
using Innovayse.Hostpanel.Shared.Authorization;
using Innovayse.Hostpanel.Shared.Controllers;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Innovayse.Hostpanel.API.Controllers;

/// <summary>Admin view of the accounting sync deliveries that failed for good, and their retry.</summary>
[Route("api/billing/accounting-events")]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
public sealed class AccountingEventsController : BaseApiController
{
    /// <summary>Wolverine bus every action dispatches through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the controller.</summary>
    /// <param name="bus">Wolverine bus every action dispatches through.</param>
    public AccountingEventsController(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>Returns a page of the accounting event deliveries that failed for good, newest first.</summary>
    /// <param name="query">The page, page size and plugin id search.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the page; 400 when paging is out of range; 401 without a session; 403 for a caller who is not an admin; 429 when the rate limit is hit.</returns>
    [HttpGet("failed")]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType(typeof(PaginatedList<FailedAccountingEventDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListFailedAsync([FromQuery] ListFailedAccountingEventsQuery query, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<PaginatedList<FailedAccountingEventDto>>>(query, ct);
        return HandleResult(outcome);
    }

    /// <summary>Delivers a failed accounting event again, with a fresh allowance of attempts.</summary>
    /// <param name="id">Accounting event record primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 204 when the record is due again; 400 when the id is invalid; 401 without a session; 403 for a caller who is not an
    /// admin; 404 with <c>ACCOUNTING_EVENT_NOT_FOUND</c>; 409 with <c>ACCOUNTING_EVENT_NOT_RETRYABLE</c> when the record has
    /// not failed; 429 when the rate limit is hit.
    /// </returns>
    [HttpPost("{id:int}/retry")]
    [Authorize(Policy = Policies.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RetryAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(new RetryAccountingEventCommand(id), ct);
        return HandleResult(outcome);
    }
}
