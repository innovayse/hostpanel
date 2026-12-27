using Innovayse.Hostpanel.API.Authorization;
using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Billing.Queries.GetMyServiceInvoices;
using Innovayse.Hostpanel.Application.Provisioning.Commands.ChangeMyServicePassword;
using Innovayse.Hostpanel.Application.Provisioning.Commands.ReinstallMyService;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Queries.GetMyServicePanelLoginDetails;
using Innovayse.Hostpanel.Application.Provisioning.Queries.GetMyServicePanelSsoUrl;
using Innovayse.Hostpanel.Application.Provisioning.Queries.ListMyServiceLocations;
using Innovayse.Hostpanel.Application.Services.Commands.AddMySshKey;
using Innovayse.Hostpanel.Application.Services.Commands.CancelMyService;
using Innovayse.Hostpanel.Application.Services.Commands.OrderMyService;
using Innovayse.Hostpanel.Application.Services.Commands.RequestMyServicePlanChange;
using Innovayse.Hostpanel.Application.Services.Commands.RevokeMySshKey;
using Innovayse.Hostpanel.Application.Services.Commands.SetupMyService;
using Innovayse.Hostpanel.Application.Services.Commands.StartMyTrial;
using Innovayse.Hostpanel.Application.Services.Commands.UpgradeMyTrial;
using Innovayse.Hostpanel.Application.Services.Commands.WithdrawCancellationRequest;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Application.Services.Queries.GetMyServiceCancellationStatus;
using Innovayse.Hostpanel.Application.Services.Queries.GetMyServiceHostingInfo;
using Innovayse.Hostpanel.Application.Services.Queries.GetMyServiceOptions;
using Innovayse.Hostpanel.Application.Services.Queries.GetMyServicePlanChangeOptions;
using Innovayse.Hostpanel.Application.Services.Queries.GetMyServices;
using Innovayse.Hostpanel.Application.Services.Queries.GetMySshAccess;
using Innovayse.Hostpanel.Application.Services.Queries.ListMySshKeys;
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
/// Client portal endpoints for viewing and ordering services.
/// Every action behind the client portal policy may also answer 503 with <c>IDENTITY_PLUGIN_UNAVAILABLE</c> (and <c>Retry-After</c>)
/// when the enabled identity plugin cannot say which account the caller acts for; the convention
/// <c>IdentityPluginUnavailableConvention</c> declares it once in the generated document.
/// </summary>
/// <remarks>
/// <para>
/// No action here checks ownership, and none may: the rule lives in the client-facing
/// <c>My*</c> handlers, which resolve the caller from the credential themselves. That is not
/// only the thin-controller rule: two of the use cases behind these routes
/// (<c>GetPanelSsoUrlQuery</c>, <c>ChangePasswordCommand</c>) are also dispatched by the admin
/// <c>ProvisioningController</c>, where acting on any client's service is legitimate, so a check
/// written here would have guaranteed nothing about the message itself and a check written on
/// the shared use case would have broken the admin path.
/// </para>
/// <para>
/// Every action below that takes a service id off the route dispatches a message implementing
/// <see cref="Innovayse.Hostpanel.Application.Common.Interfaces.ICallerScopedServiceMessage"/>, and a
/// test requests every such route with another client's service id and expects 404. A service belonging to somebody
/// else, a service that does not exist, and a caller with no client record all answer 404 with
/// <c>SERVICE_NOT_FOUND</c> and the same sentence; service ids are sequential, and telling
/// those three apart is itself a way of enumerating them.
/// </para>
/// </remarks>
[Route("api/me/services")]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
public sealed class MyServicesController : BaseApiController
{
    /// <summary>Wolverine bus every action dispatches through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the controller.</summary>
    /// <param name="bus">Wolverine bus every action dispatches through.</param>
    public MyServicesController(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>Returns all services belonging to the authenticated client.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the caller's services; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c>
    /// when the user lacks <c>ViewProductsServices</c>; 404 with <c>CLIENT_PROFILE_NOT_FOUND</c> when
    /// the caller has no client record;
    /// 429 when the rate limit is hit.
    /// </returns>
    [HttpGet]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [ProducesResponseType(typeof(IReadOnlyList<ClientServiceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMineAsync(CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<ClientServiceDto>>>(new GetMyServicesQuery(), ct);
        return HandleResult(outcome);
    }

    /// <summary>Orders a new service for the authenticated client.</summary>
    /// <param name="command">
    /// The product and billing cycle to order. Amounts are never taken from the request.
    /// </param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 201 with the new service id; 400 with <c>VALIDATION_ERROR</c> for a malformed body or
    /// <c>PRODUCT_NOT_AVAILABLE</c> when the product is not on sale or <c>PRODUCT_PRICE_UNAVAILABLE</c> when it has no price for the billing cycle, or
    /// <c>PRODUCT_LOCATION_INVALID</c> when the chosen location is not one the product allows and its platform offers; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>PlaceNewOrders</c>, or with <c>CLIENT_SUSPENDED</c> or
    /// <c>CLIENT_CLOSED</c> when the account may not order; 404 with
    /// <c>CLIENT_PROFILE_NOT_FOUND</c> or <c>PRODUCT_NOT_FOUND</c>;
    /// 409 with <c>ORDER_PRODUCT_SOLD_OUT</c> or <c>ORDER_PRODUCT_ONE_PER_CLIENT</c> when the product's cap on live
    /// services or its one-per-client rule refuses the order;
    /// 429 when the rate limit is hit.
    /// </returns>
    [HttpPost]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.PlaceNewOrders)]
    [ProducesResponseType(typeof(int), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> OrderAsync([FromBody] OrderMyServiceCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<int>>(command, ct);
        return HandleResult(outcome, id => CreatedResult("/api/me/services", id));
    }

    /// <summary>Starts the free trial of a product on the authenticated client's own account.</summary>
    /// <param name="command">The product whose trial is started, and the location chosen for its virtual server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 201 with the new service id; 400 with <c>VALIDATION_ERROR</c> for a malformed body or <c>PRODUCT_NOT_AVAILABLE</c> when
    /// the product is not on sale, <c>PRODUCT_PRICE_UNAVAILABLE</c> when it has no price, <c>PRODUCT_LOCATION_INVALID</c> when the chosen location
    /// is not one the product allows and its platform offers; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the
    /// user lacks <c>PlaceNewOrders</c>, or with <c>CLIENT_SUSPENDED</c>, <c>CLIENT_CLOSED</c> or <c>TRIAL_EMAIL_NOT_VERIFIED</c> when the client's email address is not verified; 404 with
    /// <c>CLIENT_PROFILE_NOT_FOUND</c> or <c>PRODUCT_NOT_FOUND</c>; 409 with <c>PRODUCT_TRIAL_NOT_AVAILABLE</c> when the product
    /// offers no trial, <c>ORDER_TRIAL_ALREADY_USED</c> when the client already had it, or <c>ORDER_PRODUCT_SOLD_OUT</c> or
    /// <c>ORDER_PRODUCT_ONE_PER_CLIENT</c> when the product's limits refuse it; 429 when the rate limit is hit.
    /// </returns>
    [HttpPost("trial")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.PlaceNewOrders)]
    [ProducesResponseType(typeof(int), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> StartTrialAsync([FromBody] StartMyTrialCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<int>>(command, ct);
        return HandleResult(outcome, id => CreatedResult("/api/me/services", id));
    }

    /// <summary>
    /// Generates a time-limited control-panel sign-in link for a service owned by the authenticated client.
    /// </summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the control-panel sign-in link; 400 with <c>VALIDATION_ERROR</c> for a non-positive id,
    /// <c>SERVICE_NOT_PROVISIONED</c>, <c>SERVICE_NO_SERVER_ASSIGNED</c> or, for a terminated service,
    /// <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c>; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>AllowSingleSignOn</c>, or <c>CLIENT_SSO_DISABLED</c> when the
    /// account does not allow single sign-on; 404 with
    /// <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with a panel code (<c>PANEL_ACCOUNT_NOT_FOUND</c>, <c>PANEL_PACKAGE_UNKNOWN</c>, <c>PANEL_PASSWORD_REJECTED</c>, <c>PANEL_LIMIT_REACHED</c>, <c>PANEL_OPERATION_NOT_SUPPORTED</c> or <c>PANEL_PLUGIN_CONFLICT</c>) when the panel plugin that serves the server refuses the request; 502 with <c>PANEL_ACCESS_DENIED</c> or <c>PANEL_REFUSED</c> when the panel refuses it outright; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c> when that plugin is switched off or not configured; 
    /// 502 with <c>SERVICE_PANEL_SSO_UPSTREAM_FAILED</c> when the provider cannot issue one, or
    /// <c>SERVICE_PANEL_SSO_URL_UPSTREAM_FAILED</c> when the panel answered an address that is not on its own server;
    /// 429 when the rate limit is hit.
    /// </returns>
    [HttpGet("{id:int}/panel-sso")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.AllowSingleSignOn)]
    [ProducesResponseType(typeof(PanelSsoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetPanelSsoUrlAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<PanelSsoDto>>(
            new GetMyServicePanelSsoUrlQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// Reads how the authenticated client signs in by hand to the panel of one of their own services (the panel's sign in page, the
    /// user name, the domain and the server), for a panel that cannot issue a single sign on link. It never carries a password.
    /// </summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the login details; 400 with <c>VALIDATION_ERROR</c> for a non-positive id, <c>SERVICE_NOT_PROVISIONED</c>,
    /// <c>SERVICE_NO_SERVER_ASSIGNED</c> or, for a terminated service, <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c>; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>AllowSingleSignOn</c>, or <c>CLIENT_SSO_DISABLED</c> when the account does
    /// not allow single sign on; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with a panel code
    /// (<c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin has no login capability, or another panel refusal code); 502 with
    /// <c>PANEL_ACCESS_DENIED</c>, <c>PANEL_REFUSED</c> or <c>SERVICE_CREDENTIALS_UPSTREAM_FAILED</c>; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c>
    /// when that plugin is switched off or not configured; 429 when the rate limit is hit.
    /// </returns>
    [HttpGet("{id:int}/panel-login")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.AllowSingleSignOn)]
    [ProducesResponseType(typeof(PanelLoginDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetPanelLoginDetailsAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<PanelLoginDetailsDto>>(new GetMyServicePanelLoginDetailsQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// Submits a cancellation request for a client service: an immediate one terminates the service
    /// now, an end-of-period one marks it to end with its current cycle.
    /// </summary>
    /// <param name="id">Client service primary key; wins over any id in the body.</param>
    /// <param name="command">The cancellation type and an optional reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 on success; 400 with <c>VALIDATION_ERROR</c> for a malformed body; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>PlaceNewOrders</c>; 404 with
    /// <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with
    /// <c>CANCELLATION_ALREADY_PENDING</c> when a request is already open or <c>SERVICE_ALREADY_TERMINATED</c>
    /// when the service has already ended;
    /// 429 when the rate limit is hit.
    /// </returns>
    [HttpPost("{id:int}/cancel")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.PlaceNewOrders)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelAsync(int id, [FromBody] CancelMyServiceCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(command with { ServiceId = id }, ct);
        return HandleResultOk(outcome);
    }

    /// <summary>
    /// Withdraws the open end-of-period cancellation request of one of the caller's own services, so the service is no longer
    /// terminated at the end of its billing period because of it.
    /// </summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 204 when withdrawn; 400 with <c>VALIDATION_ERROR</c> for a non-positive id; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>PlaceNewOrders</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the service
    /// is not the caller's, or with <c>CANCELLATION_REQUEST_NOT_FOUND</c> when it has no open end-of-period request;
    /// 429 when the rate limit is hit.
    /// </returns>
    [HttpDelete("{id:int}/cancellation")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.PlaceNewOrders)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> WithdrawCancellationAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(new WithdrawMyCancellationCommand(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// Upgrades one of the caller's running free trials to a paid service now: raises the invoice of its first paid period.
    /// </summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 on success, or when the trial already awaits payment; 400 with <c>VALIDATION_ERROR</c> for a non-positive id, or with
    /// <c>SERVICE_NOT_ACTIVE</c> when the trial service is not active; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>PlaceNewOrders</c>, or with <c>CLIENT_SUSPENDED</c> or
    /// <c>CLIENT_CLOSED</c> when the account may not transact; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's;
    /// 409 with <c>SERVICE_NOT_IN_TRIAL</c> when the service is not in a running free trial, or with <c>CANCELLATION_ALREADY_PENDING</c> when a cancellation of the service is pending;
    /// 429 when the rate limit is hit.
    /// </returns>
    [HttpPost("{id:int}/upgrade-trial")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.PlaceNewOrders)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpgradeTrialAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(new UpgradeMyTrialCommand(id), ct);
        return HandleResultOk(outcome);
    }

    /// <summary>
    /// Sets up a pending service with hosting details (domain, username, password) and triggers
    /// provisioning.
    /// </summary>
    /// <param name="id">Client service primary key; wins over any id in the body.</param>
    /// <param name="command">The hosting details to set up.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 on successful setup and provisioning; 400 with <c>VALIDATION_ERROR</c> or
    /// <c>SERVICE_NOT_PENDING</c>; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks
    /// <c>PlaceNewOrders</c>; 402 with <c>SERVICE_FIRST_INVOICE_UNPAID</c> when the first invoice is not paid in full;
    /// 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's;
    /// 409 with <c>PRODUCT_PACKAGE_MISSING</c> when the product names no hosting package,
    /// <c>PRODUCT_SERVER_GROUP_REQUIRED</c> when it has no server group and servers run several panels, or
    /// <c>PROVISIONING_USERNAME_TAKEN</c> when the username is in use on the server and another one is needed, or
    /// <c>PROVISIONING_ACCOUNT_CONFLICT</c> when the create met another account under the username, or
    /// <c>PANEL_USERNAME_INVALID</c> or <c>PANEL_DOMAIN_INVALID</c> when the panel would never accept the stored username or domain;
    /// 502 with <c>PROVISIONING_UPSTREAM_FAILED</c> when the provider rejects the request; 503 with
    /// <c>NO_ELIGIBLE_SERVER</c> when no server has room, or <c>PROVISIONING_OUTCOME_UNKNOWN</c> when the provider could not tell
    /// whether the account was created and the call is to be retried;
    /// 429 when the rate limit is hit.
    /// </returns>
    [HttpPost("{id:int}/setup")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.PlaceNewOrders)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status402PaymentRequired)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SetupAsync(int id, [FromBody] SetupMyServiceCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(command with { ServiceId = id }, ct);
        return HandleResultOk(outcome);
    }

    /// <summary>Returns the invoices charged to a service owned by the authenticated client.</summary>
    /// <remarks>
    /// The only action on this controller whose use case scopes itself to the caller. The reply
    /// carries the count of the caller's unattributable invoices alongside the list, because an
    /// empty list here means "nothing is recorded against this service", which is a weaker claim
    /// than "nothing was charged": see <see cref="ServiceInvoicesDto"/>.
    /// </remarks>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the service's invoices; 400 with <c>VALIDATION_ERROR</c> for a non-positive id; 401 without a session;
    /// 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>ViewProductsServices</c> or
    /// <c>ViewPayInvoices</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's;
    /// 429 when the rate limit is hit.
    /// </returns>
    [HttpGet("{id:int}/invoices")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices | ClientPermission.ViewPayInvoices)]
    [ProducesResponseType(typeof(ServiceInvoicesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetInvoicesAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<ServiceInvoicesDto>>(new GetMyServiceInvoicesQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Returns the cancellation status for a client service.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the cancellation status; 400 with <c>VALIDATION_ERROR</c> for a non-positive id; 401 without a session;
    /// 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>ViewProductsServices</c>; 404
    /// with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's;
    /// 429 when the rate limit is hit.
    /// </returns>
    [HttpGet("{id:int}/cancellation-status")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [ProducesResponseType(typeof(CancellationStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCancellationStatusAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<CancellationStatusDto>>(
            new GetMyServiceCancellationStatusQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// Names every location the product of one of the caller's services allows, so the service screen shows the location its server
    /// stands in by name, whether the product fixes it or lets the client choose.
    /// </summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the locations in the product's order, a location the platform no longer lists named by its id, empty when the product
    /// allows none; 400 with <c>VALIDATION_ERROR</c> for a non-positive id; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>ViewProductsServices</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the
    /// service is not the caller's; 409 with a panel code the platform refused with; 502 with
    /// <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c>; 503 with <c>NO_ELIGIBLE_SERVER</c> or <c>PANEL_PLUGIN_UNAVAILABLE</c>; 429 when
    /// the rate limit is hit.
    /// </returns>
    [HttpGet("{id:int}/locations")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [ProducesResponseType(typeof(IReadOnlyList<VirtualServerLocationDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ListLocationsAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<VirtualServerLocationDto>>>(
            new ListMyServiceLocationsQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Returns the configurable options one of the caller's services runs with.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the options, empty when the service has none; 400 with <c>VALIDATION_ERROR</c> for a non-positive id;
    /// 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>ViewProductsServices</c>;
    /// 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 429 when the rate limit is hit.
    /// </returns>
    [HttpGet("{id:int}/options")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [ProducesResponseType(typeof(IReadOnlyList<ServiceOptionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOptionsAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<ServiceOptionDto>>>(new GetMyServiceOptionsQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Reads the live nameservers and certificate of the domain on one of the caller's services.</summary>
    /// <remarks>
    /// The domain is read from the service, never from the request, and the probe refuses any name that
    /// is not a public host. Rate-limited as an upstream call: it reaches out over the network.
    /// </remarks>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the nameservers and certificate (empty when the service has no domain or nothing could be
    /// read); 400 with <c>VALIDATION_ERROR</c> for a non-positive id; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>ViewProductsServices</c>; 404 with
    /// <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 429 when the upstream rate limit
    /// is exceeded.
    /// </returns>
    [HttpGet("{id:int}/hosting-info")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [EnableRateLimiting(RateLimitPolicies.Upstream)]
    [ProducesResponseType(typeof(HostingInfoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> GetHostingInfoAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<HostingInfoDto>>(new GetMyServiceHostingInfoQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Changes the hosting account password for a client service.</summary>
    /// <param name="id">Client service primary key; wins over any id in the body.</param>
    /// <param name="command">The new password.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 on success; 400 with <c>VALIDATION_ERROR</c>, <c>SERVICE_NOT_PROVISIONED</c>,
    /// <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> for a terminated service or <c>SERVICE_NO_SERVER_ASSIGNED</c>; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user
    /// lacks <c>ViewModifyPasswords</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the
    /// caller's; 409 with a panel code (<c>PANEL_ACCOUNT_NOT_FOUND</c>, <c>PANEL_PACKAGE_UNKNOWN</c>, <c>PANEL_PASSWORD_REJECTED</c>, <c>PANEL_LIMIT_REACHED</c>, <c>PANEL_OPERATION_NOT_SUPPORTED</c> or <c>PANEL_PLUGIN_CONFLICT</c>) when the panel plugin that serves the server refuses the request; 502 with <c>PANEL_ACCESS_DENIED</c> or <c>PANEL_REFUSED</c> when the panel refuses it outright; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c> when that plugin is switched off or not configured; 
    /// 502 with <c>SERVICE_PASSWORD_UPSTREAM_FAILED</c> when the provider rejects the change;
    /// 429 when the rate limit is hit.
    /// </returns>
    [HttpPost("{id:int}/change-password")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ChangePasswordAsync(
        int id, [FromBody] ChangeMyServicePasswordCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(command with { ServiceId = id }, ct);
        return HandleResultOk(outcome);
    }

    /// <summary>Reinstalls the hosting account of one of the caller's services, when its product allows a client to.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 on success or when the panel accepted the reinstall; 400 with <c>VALIDATION_ERROR</c>, <c>SERVICE_NOT_ACTIVE</c>, <c>SERVICE_NOT_PROVISIONED</c>,
    /// <c>SERVICE_HOSTING_ACCOUNT_REMOVED</c> or <c>SERVICE_NO_SERVER_ASSIGNED</c>; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>ViewModifyPasswords</c> or <c>SERVICE_REINSTALL_FORBIDDEN</c> when the
    /// product does not allow it; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with
    /// <c>SERVICE_WIPE_ALREADY_RUNNING</c> when a reinstall or rebuild of it runs or has just finished, or with a panel code;
    /// 502 with <c>SERVICE_REINSTALL_UPSTREAM_FAILED</c>; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c>; 429 when the rate limit is hit.
    /// </returns>
    [HttpPost("{id:int}/reinstall")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.ServiceWipe)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ReinstallAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(new ReinstallMyServiceCommand(id), ct);
        return HandleResultOk(outcome);
    }

    /// <summary>Gets the SSH access summary of one of the caller's services.</summary>
    /// <remarks>
    /// Server, provider, hosting account, hostname and port are all resolved from the service on
    /// the server side. Rate-limited as an upstream call: it may ask the hosting server.
    /// </remarks>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the summary; 400 with <c>VALIDATION_ERROR</c> for a non-positive id; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>ViewProductsServices</c>; 404 with
    /// <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 429 when the upstream rate limit
    /// is exceeded.
    /// </returns>
    [HttpGet("{id:int}/ssh")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [EnableRateLimiting(RateLimitPolicies.Upstream)]
    [ProducesResponseType(typeof(SshAccessDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> GetSshAccessAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<SshAccessDto>>(new GetMySshAccessQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Lists the SSH keys of one of the caller's services.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the keys; 400 with <c>VALIDATION_ERROR</c> for a non-positive id; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>ViewProductsServices</c>; 404 with
    /// <c>SERVICE_NOT_FOUND</c> when the service is not the caller's; 409 with
    /// <c>SSH_ACCESS_UNAVAILABLE</c> when the service is inactive; 429 when the upstream rate limit is
    /// exceeded.
    /// </returns>
    [HttpGet("{id:int}/ssh/keys")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [EnableRateLimiting(RateLimitPolicies.Upstream)]
    [ProducesResponseType(typeof(IReadOnlyList<SshKeyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ListSshKeysAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<SshKeyDto>>>(new ListMySshKeysQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Adds an ED25519 public key to one of the caller's services.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="command">Label and public key. No server, account or path is accepted.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 201 with the key; 400 with <c>VALIDATION_ERROR</c>, <c>SSH_KEY_INVALID</c> or
    /// <c>SSH_PRIVATE_KEY_REJECTED</c>; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user
    /// lacks <c>ViewModifyPasswords</c>; 404 with <c>SERVICE_NOT_FOUND</c>; 409 with
    /// <c>SSH_KEY_ALREADY_INSTALLED</c>, <c>SSH_KEY_LIMIT_REACHED</c> or <c>SSH_ACCESS_UNAVAILABLE</c>;
    /// 429 when the key rate limit is exceeded; 503 with <c>SSH_SERVER_UNAVAILABLE</c>.
    /// </returns>
    [HttpPost("{id:int}/ssh/keys")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.SshKeys)]
    [ProducesResponseType(typeof(SshKeyDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> AddSshKeyAsync(
        int id, [FromBody] AddMySshKeyCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<SshKeyDto>>(command with { ServiceId = id }, ct);
        return HandleResult(outcome, key => CreatedResult($"/api/me/services/{id}/ssh/keys", key));
    }

    /// <summary>Revokes one SSH key of one of the caller's services.</summary>
    /// <param name="id">The client service id, like every other route of this controller.</param>
    /// <param name="keyId">The key's public id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 204 on success; 400 with <c>VALIDATION_ERROR</c> for a malformed id; 401 without a session; 403 with
    /// <c>CLIENT_PERMISSION_DENIED</c> when the user lacks <c>ViewModifyPasswords</c>; 404 with
    /// <c>SERVICE_NOT_FOUND</c> or <c>SSH_KEY_NOT_FOUND</c>; 409 with <c>SSH_KEY_STALE</c> or
    /// <c>SSH_ACCESS_UNAVAILABLE</c>; 429 when the key rate limit is exceeded; 503 with
    /// <c>SSH_SERVER_UNAVAILABLE</c> when the server did not confirm.
    /// </returns>
    [HttpDelete("{id:int}/ssh/keys/{keyId:guid}")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.SshKeys)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> RevokeSshKeyAsync(int id, Guid keyId, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result>(new RevokeMySshKeyCommand(id, keyId), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// Lists the plans one of the caller's services can move to, each with the prorated amount the client is shown
    /// before confirming.
    /// </summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the plans (an empty list when there is nowhere to move); 400 with <c>VALIDATION_ERROR</c> for a
    /// non-positive id, or with <c>SERVICE_PLAN_CHANGE_NOT_ACTIVE</c> / <c>SERVICE_CHANGE_NO_RENEWAL_DATE</c> for a service whose plan
    /// cannot change; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks
    /// <c>ViewProductsServices</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the service is not the caller's;
    /// 429 when the rate limit is hit.
    /// </returns>
    [HttpGet("{id:int}/plan-change-options")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [ProducesResponseType(typeof(IReadOnlyList<ServicePlanChangeOptionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPlanChangeOptionsAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<ServicePlanChangeOptionDto>>>(
            new GetMyServicePlanChangeOptionsQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// Moves a client service to another plan of its product group. An upgrade raises the invoice of the prorated
    /// charge and changes the plan when it is paid; a downgrade credits the prorated amount to the balance, at once or once
    /// staff approve it, as the billing setting says.
    /// </summary>
    /// <param name="id">Client service primary key; wins over any id in the body.</param>
    /// <param name="command">The plan to move to.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with where the request stands; 400 with <c>VALIDATION_ERROR</c> for a malformed body, or with
    /// <c>SERVICE_PLAN_CHANGE_NOT_ACTIVE</c>, <c>SERVICE_CHANGE_NO_RENEWAL_DATE</c>, <c>SERVICE_CHANGE_SAME_PRODUCT</c>,
    /// <c>SERVICE_CHANGE_SAME_PRICE</c>, <c>SERVICE_CHANGE_PRODUCT_NOT_AVAILABLE</c> or <c>SERVICE_CHANGE_PRICE_UNAVAILABLE</c>
    /// when the move is refused; 401 without a session; 403 with <c>CLIENT_PERMISSION_DENIED</c> when the user lacks
    /// <c>PlaceNewOrders</c>, or <c>CLIENT_SUSPENDED</c> / <c>CLIENT_CLOSED</c>; 404 with <c>SERVICE_NOT_FOUND</c> when the
    /// service is not the caller's, or <c>PRODUCT_NOT_FOUND</c>; 409 with <c>SERVICE_CHANGE_ALREADY_PENDING</c> when a request
    /// is already open, or <c>PRODUCT_PACKAGE_MISSING</c> when the new plan names no hosting package;
    /// 502 with <c>SERVICE_PACKAGE_UPSTREAM_FAILED</c> when the hosting panel refuses the new package (the request stays
    /// Approved for staff to retry); 429 when the rate limit is hit.
    /// </returns>
    [HttpPost("{id:int}/plan-change")]
    [Authorize(Policy = Policies.Client)]
    [RequiresClientPermission(ClientPermission.PlaceNewOrders)]
    [ProducesResponseType(typeof(ServicePlanChangeResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> RequestPlanChangeAsync(
        int id, [FromBody] RequestMyServicePlanChangeCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<ServicePlanChangeResultDto>>(command with { ServiceId = id }, ct);
        return HandleResult(outcome);
    }
}
