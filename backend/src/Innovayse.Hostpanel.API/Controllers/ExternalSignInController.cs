using Innovayse.Hostpanel.API.Auth;
using Innovayse.Hostpanel.Application.Admin.Plugins.Common;
using Innovayse.Hostpanel.Application.Auth.Commands.CompleteExternalSignIn;
using Innovayse.Hostpanel.Application.Auth.Commands.StartExternalSignIn;
using Innovayse.Hostpanel.Application.Auth.Commands.UnlinkExternalLogin;
using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Auth.Queries.GetSignInProviderIcon;
using Innovayse.Hostpanel.Application.Auth.Queries.ListMyExternalLogins;
using Innovayse.Hostpanel.Application.Auth.Queries.ListSignInProviders;
using Innovayse.Hostpanel.Domain.Auth.Enums;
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
/// Sign-in with an external identity provider supplied by a sign-in plugin. The client portal's server drives the browser
/// side: it calls start or link, keeps the returned binding secret in an HttpOnly <c>__Host-</c> cookie, receives the
/// provider's callback and relays it to <c>complete</c>, then opens its own session with the returned token, the same way
/// it does after a password sign-in.
/// </summary>
/// <remarks>
/// Every route answers 404 unless the deployment is in local mode (<see cref="LocalModeOnlyFilter"/>): under external
/// sign-on the provider owns the accounts. All of them share the <see cref="RateLimitPolicies.Auth"/> limit.
/// </remarks>
[Route("api/auth")]
[TypeFilter(typeof(LocalModeOnlyFilter))]
[EnableRateLimiting(RateLimitPolicies.Auth)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
public sealed class ExternalSignInController : BaseApiController
{
    /// <summary>Wolverine bus every action dispatches through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the controller.</summary>
    /// <param name="bus">Wolverine bus every action dispatches through.</param>
    public ExternalSignInController(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>Lists the external sign-in providers offered on the login page.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the providers (possibly none); 404 when local sign-in is not enabled; 429 when the rate limit is hit.</returns>
    [HttpGet("external/providers")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(IReadOnlyList<SignInProviderDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListProvidersAsync(CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<SignInProviderDto>>>(new ListSignInProvidersQuery(), ct);
        return HandleResult(outcome);
    }

    /// <summary>Serves the icon of a usable sign-in provider.</summary>
    /// <param name="provider">The provider key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the image; 404 for an unknown provider or one without an icon.</returns>
    [HttpGet("external/{provider}/icon")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(byte[]), StatusCodes.Status200OK, "image/svg+xml", "image/png")]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    public async Task<IActionResult> GetIconAsync(string provider, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<PluginIconDto>>(new GetSignInProviderIconQuery(provider), ct);
        return HandleResult(outcome, icon => InlineImage(icon.Content, icon.ContentType, icon.ETag));
    }

    /// <summary>Starts an anonymous sign-in with the provider.</summary>
    /// <param name="provider">The provider key.</param>
    /// <param name="body">Where to return afterwards.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the authorization address and the binding secret; 400 for a return path that is not local; 401 when the plugin fails; 404 for an unknown provider.</returns>
    [HttpPost("external/{provider}/start")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ExternalSignInStartedDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> StartAsync(string provider, [FromBody] ExternalSignInReturn? body, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<ExternalSignInStartedDto>>(
            new StartExternalSignInCommand(provider, body?.ReturnPath, ExternalSignInPurpose.SignIn), ct);
        return HandleResult(outcome);
    }

    /// <summary>Starts linking the provider's identity to the signed-in caller's account.</summary>
    /// <param name="provider">The provider key.</param>
    /// <param name="body">Where to return afterwards.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the authorization address and the binding secret; 400 for a return path that is not local; 401 when not signed in or the plugin fails; 404 for an unknown provider.</returns>
    [HttpPost("external/{provider}/link")]
    [Authorize(Policy = Policies.Member)]
    [ProducesResponseType(typeof(ExternalSignInStartedDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> LinkAsync(string provider, [FromBody] ExternalSignInReturn? body, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<ExternalSignInStartedDto>>(
            new StartExternalSignInCommand(provider, body?.ReturnPath, ExternalSignInPurpose.Link), ct);
        return HandleResult(outcome);
    }

    /// <summary>
    /// Completes an attempt with the provider's callback values and the browser's binding secret, relayed by the client
    /// portal's server. Anonymous: the stored attempt, not the caller, says whether it signs in or links.
    /// </summary>
    /// <param name="provider">The provider key.</param>
    /// <param name="command">The callback values and the binding secret.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the outcome (and the token for a sign-in); 401, 404 or 409 with the refusal's code.</returns>
    [HttpPost("external/{provider}/complete")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ExternalSignInCompletedDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CompleteAsync(string provider, [FromBody] CompleteExternalSignInCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var outcome = await _bus.InvokeAsync<Result<ExternalSignInCompletedDto>>(command with { ProviderKey = provider }, ct);
        return HandleResult(outcome);
    }

    /// <summary>Lists the caller's linked external identities.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the links and whether the account has a password; 401 when not signed in.</returns>
    [HttpGet("me/external-logins")]
    [Authorize(Policy = Policies.Member)]
    [ProducesResponseType(typeof(ExternalLoginListDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListMineAsync(CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<ExternalLoginListDto>>(new ListMyExternalLoginsQuery(), ct);
        return HandleResult(outcome);
    }

    /// <summary>Unlinks the caller's identity of a provider.</summary>
    /// <param name="provider">The provider key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the provider; 404 <c>EXTERNAL_LOGIN_NOT_FOUND</c>; 409 <c>EXTERNAL_LOGIN_LAST_METHOD_CONFLICT</c>.</returns>
    [HttpDelete("me/external-logins/{provider}")]
    [Authorize(Policy = Policies.Member)]
    [ProducesResponseType(typeof(ExternalLoginUnlinkedDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UnlinkAsync(string provider, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<ExternalLoginUnlinkedDto>>(new UnlinkExternalLoginCommand(provider), ct);
        return HandleResult(outcome);
    }
}
