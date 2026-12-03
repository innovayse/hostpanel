using Innovayse.Hostpanel.API.Authorization;
using Innovayse.Hostpanel.Application.Certificates.Commands.ReissueMyCertificate;
using Innovayse.Hostpanel.Application.Certificates.Commands.SubmitMyCertificate;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Certificates.Queries.DownloadMyCertificate;
using Innovayse.Hostpanel.Application.Certificates.Queries.GetMyCertificate;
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
/// Client portal endpoints for the certificate behind one of the caller's services: read it, submit the CSR that orders it,
/// reissue it with a new CSR, and download the issued certificate. No endpoint accepts or answers a private key.
/// </summary>
/// <remarks>
/// No action here checks ownership: every action dispatches a message implementing
/// <see cref="Innovayse.Hostpanel.Application.Common.Interfaces.ICallerScopedServiceMessage"/>, whose handler resolves the caller,
/// so a service of somebody else answers 404 with <c>SERVICE_NOT_FOUND</c>. The submit and the reissue call the certificate
/// authority and share the <see cref="RateLimitPolicies.Upstream"/> budget; reads need
/// <see cref="ClientPermission.ViewProductsServices"/>, changes need <see cref="ClientPermission.ViewModifyPasswords"/>.
/// </remarks>
[Route("api/me/services/{id:int}/certificate")]
[Authorize(Policy = Policies.Client)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
public sealed class MyCertificateController : BaseApiController
{
    /// <summary>Wolverine bus every action dispatches through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the controller.</summary>
    /// <param name="bus">Wolverine bus every action dispatches through.</param>
    public MyCertificateController(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>Reads the certificate of one of the caller's services.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the certificate (no CSR, no key, no organization contact); 404 with <c>SERVICE_NOT_FOUND</c>; 409 with
    /// <c>SERVICE_NOT_CERTIFICATE</c> or <c>SERVER_NOT_CERTIFICATE</c>.
    /// </returns>
    [HttpGet]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [EnableRateLimiting(RateLimitPolicies.Upstream)]
    [ProducesResponseType(typeof(CertificateDetailsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<CertificateDetailsDto>>(new GetMyCertificateQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Submits the CSR, the names and the validation method, which orders the certificate.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="command">The request; the service id is taken from the route.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the certificate; 400 with <c>VALIDATION_ERROR</c> or <c>SERVICE_NOT_ACTIVE</c>; 404 with <c>SERVICE_NOT_FOUND</c>;
    /// 409 with <c>CERTIFICATE_ORDER_STATE_INVALID</c> or an authority refusal (<c>PANEL_*</c>); 422 with a CSR or request code
    /// (<c>CERTIFICATE_*</c>); 502 with <c>SERVICE_CERTIFICATE_UPSTREAM_FAILED</c>.
    /// </returns>
    [HttpPost]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.Upstream)]
    [ProducesResponseType(typeof(CertificateDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> SubmitAsync(int id, [FromBody] SubmitMyCertificateCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<CertificateDetailsDto>>(command with { ServiceId = id }, ct);
        return HandleResult(outcome);
    }

    /// <summary>Reissues the issued certificate with a new CSR.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="command">The request; the service id is taken from the route.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// 200 with the certificate; 400 with <c>VALIDATION_ERROR</c> or <c>SERVICE_NOT_ACTIVE</c>; 404 with <c>SERVICE_NOT_FOUND</c>;
    /// 409 with <c>CERTIFICATE_ORDER_STATE_INVALID</c> or an authority refusal; 422 with a CSR or request code; 502 with
    /// <c>SERVICE_CERTIFICATE_UPSTREAM_FAILED</c>.
    /// </returns>
    [HttpPost("reissue")]
    [RequiresClientPermission(ClientPermission.ViewModifyPasswords)]
    [EnableRateLimiting(RateLimitPolicies.Upstream)]
    [ProducesResponseType(typeof(CertificateDetailsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> ReissueAsync(int id, [FromBody] ReissueMyCertificateCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<CertificateDetailsDto>>(command with { ServiceId = id }, ct);
        return HandleResult(outcome);
    }

    /// <summary>Downloads the issued certificate and its chain in PEM form. Never a key.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the certificate; 404 with <c>SERVICE_NOT_FOUND</c>; 409 with <c>SERVICE_NOT_CERTIFICATE</c> or <c>CERTIFICATE_NOT_ISSUED</c>.</returns>
    [HttpGet("download")]
    [RequiresClientPermission(ClientPermission.ViewProductsServices)]
    [ProducesResponseType(typeof(IssuedCertificateDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> DownloadAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IssuedCertificateDto>>(new DownloadMyCertificateQuery(id), ct);
        return HandleResult(outcome);
    }
}
