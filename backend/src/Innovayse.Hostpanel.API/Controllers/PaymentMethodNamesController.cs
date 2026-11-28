using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Billing.Queries.ListPaymentMethodNames;
using Innovayse.Hostpanel.Shared.Authorization;
using Innovayse.Hostpanel.Shared.Controllers;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Innovayse.Hostpanel.API.Controllers;

/// <summary>
/// The readable names of the payment gateways payments are stored under, read by the admin panel and the client portal
/// alike so that one gateway id has one name everywhere. The names come from <see cref="PaymentGatewayNames"/>.
/// </summary>
[Route("api/payment-method-names")]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
public sealed class PaymentMethodNamesController : BaseApiController
{
    /// <summary>Wolverine bus every action dispatches through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the controller.</summary>
    /// <param name="bus">Wolverine bus every action dispatches through.</param>
    public PaymentMethodNamesController(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>Lists the name of every gateway id stored on an invoice or a payment, and of every installed payment plugin.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the names, built-in methods left out; 401 without a signed-in caller; 429 when the rate limit is hit.</returns>
    [HttpGet]
    [Authorize(Policy = Policies.Member)]
    [ProducesResponseType(typeof(IReadOnlyList<PaymentMethodNameDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListAsync(CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<PaymentMethodNameDto>>>(new ListPaymentMethodNamesQuery(), ct);
        return HandleResult(outcome);
    }
}
