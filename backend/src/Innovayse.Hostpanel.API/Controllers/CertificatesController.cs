using Innovayse.Hostpanel.Application.Certificates.Commands.CancelServiceCertificate;
using Innovayse.Hostpanel.Application.Certificates.Commands.RefreshServiceCertificate;
using Innovayse.Hostpanel.Application.Certificates.Commands.RenewServiceCertificate;
using Innovayse.Hostpanel.Application.Certificates.Commands.RevokeServiceCertificate;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Certificates.Queries.GetServiceCertificate;
using Innovayse.Hostpanel.Application.Certificates.Queries.ListCertificateProducts;
using Innovayse.Hostpanel.Shared.Authorization;
using Innovayse.Hostpanel.Shared.Controllers;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Innovayse.Hostpanel.API.Controllers;

/// <summary>
/// Staff endpoints for the certificates sold through certificate plugins: the certificate of a service and its actions (refresh,
/// renew, cancel, revoke), and the products of an authority account for binding a certificate product.
/// </summary>
[Authorize(Policy = Policies.Admin)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status429TooManyRequests)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status502BadGateway)]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status503ServiceUnavailable)]
public sealed class CertificatesController : BaseApiController
{
    /// <summary>Wolverine bus every action dispatches through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Creates the controller.</summary>
    /// <param name="bus">Wolverine bus every action dispatches through.</param>
    public CertificatesController(IMessageBus bus)
    {
        _bus = bus;
    }

    /// <summary>Reads the certificate of a service, with the authority's references.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the certificate; 404 with <c>SERVICE_NOT_FOUND</c>; 409 with <c>SERVICE_NOT_CERTIFICATE</c> or <c>SERVER_NOT_CERTIFICATE</c>.</returns>
    [HttpGet("api/admin/services/{id:int}/certificate")]
    [ProducesResponseType(typeof(CertificateDetailsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<CertificateDetailsDto>>(new GetServiceCertificateQuery(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Brings the certificate of a service up to date now.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the certificate; 404; 409 with a state or panel code; 502 with <c>SERVICE_CERTIFICATE_UPSTREAM_FAILED</c>.</returns>
    [HttpPost("api/admin/services/{id:int}/certificate/refresh")]
    [ProducesResponseType(typeof(CertificateDetailsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RefreshAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<CertificateDetailsDto>>(new RefreshServiceCertificateCommand(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Renews the certificate of an active service: a new order linked to the current one.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the certificate; 400 with <c>SERVICE_NOT_ACTIVE</c>; 404; 409 with <c>CERTIFICATE_ORDER_STATE_INVALID</c> or a panel code; 502.</returns>
    [HttpPost("api/admin/services/{id:int}/certificate/renew")]
    [ProducesResponseType(typeof(CertificateDetailsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RenewAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<CertificateDetailsDto>>(new RenewServiceCertificateCommand(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Cancels the certificate order of a service before it is issued.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the certificate; 404; 409 with <c>CERTIFICATE_ORDER_STATE_INVALID</c> when it is issued, or a panel code; 502.</returns>
    [HttpPost("api/admin/services/{id:int}/certificate/cancel")]
    [ProducesResponseType(typeof(CertificateDetailsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CancelAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<CertificateDetailsDto>>(new CancelServiceCertificateCommand(id), ct);
        return HandleResult(outcome);
    }

    /// <summary>Revokes the issued certificate of a service. Irreversible; the body must confirm it.</summary>
    /// <param name="id">Client service primary key.</param>
    /// <param name="command">The request with <c>confirm: true</c>; the service id is taken from the route.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the certificate; 400 with <c>VALIDATION_ERROR</c> when not confirmed; 404; 409 with <c>CERTIFICATE_ORDER_STATE_INVALID</c>, <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the authority's plugin does not declare revoke, or another panel code; 502.</returns>
    [HttpPost("api/admin/services/{id:int}/certificate/revoke")]
    [ProducesResponseType(typeof(CertificateDetailsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> RevokeAsync(int id, [FromBody] RevokeServiceCertificateCommand command, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<CertificateDetailsDto>>(command with { ServiceId = id }, ct);
        return HandleResult(outcome);
    }

    /// <summary>Lists the products of the certificate authority account a server stands for.</summary>
    /// <param name="id">Server identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>200 with the products; 404 with <c>SERVER_NOT_FOUND</c>; 409 with <c>SERVER_NOT_CERTIFICATE</c> or a panel code; 502; 503 with <c>PANEL_PLUGIN_UNAVAILABLE</c>.</returns>
    [HttpGet("api/admin/servers/{id:int}/certificate/products")]
    [ProducesResponseType(typeof(IReadOnlyList<CertificateProductDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListProductsAsync(int id, CancellationToken ct)
    {
        var outcome = await _bus.InvokeAsync<Result<IReadOnlyList<CertificateProductDto>>>(new ListCertificateProductsQuery(id), ct);
        return HandleResult(outcome);
    }
}
