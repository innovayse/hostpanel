using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Application.Services.Extensions;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Certificates.Commands.ActivateCertificateService;

/// <summary>
/// Records the certificate of a pending certificate service on an authority account. The product's package names the authority's
/// product, which must be one the account lists; the term follows the service's billing cycle when the product sells it, and is
/// otherwise the product's shortest. Idempotent: a service that already has its certificate record gets the same answer. The
/// service itself belongs to the Services module, which activates it on the answered account.
/// </summary>
public sealed class ActivateCertificateServiceHandler
{
    /// <summary>The term of a billing cycle in months; a certificate is sold by the year, so any shorter cycle orders a year.</summary>
    private const int DefaultTermMonths = 12;

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the service and the authority account the product names.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Picks an authority account from the product's group.</summary>
    private readonly IServerSelector _servers;

    /// <summary>Tells which modules certificate plugins serve.</summary>
    private readonly ICertificateGatewayFactory _gateways;

    /// <summary>Reads the authority account's products.</summary>
    private readonly CertificateProductCatalog _catalog;

    /// <summary>The clock the activation is dated by.</summary>
    private readonly IClock _clock;

    /// <summary>Logs the activation by ids only.</summary>
    private readonly ILogger<ActivateCertificateServiceHandler> _logger;

    /// <summary>Initializes a new instance of <see cref="ActivateCertificateServiceHandler"/>.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="bus">Reads the service and the authority account the product names.</param>
    /// <param name="servers">Picks an authority account from the product's group.</param>
    /// <param name="gateways">Tells which modules certificate plugins serve.</param>
    /// <param name="catalog">Reads the authority account's products.</param>
    /// <param name="clock">The clock the activation is dated by.</param>
    /// <param name="logger">Logs the activation by ids only.</param>
    public ActivateCertificateServiceHandler(
        IHostpanelDbContext context,
        IMessageBus bus,
        IServerSelector servers,
        ICertificateGatewayFactory gateways,
        CertificateProductCatalog catalog,
        IClock clock,
        ILogger<ActivateCertificateServiceHandler> logger)
    {
        _context = context;
        _bus = bus;
        _servers = servers;
        _gateways = gateways;
        _catalog = catalog;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Handles <see cref="ActivateCertificateServiceCommand"/>.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The account and reference the service is activated with, or <c>SERVICE_NOT_FOUND</c>, <c>SERVICE_NOT_PENDING</c>, <c>PRODUCT_PACKAGE_MISSING</c> when the product names no
    /// certificate product, <c>PRODUCT_SERVER_GROUP_REQUIRED</c> when it names neither an authority account nor a server group,
    /// <c>NO_ELIGIBLE_SERVER</c> when the named account is gone or the group has no authority account a certificate plugin serves,
    /// <c>SERVER_NOT_CERTIFICATE</c> when no certificate plugin serves the named account, <c>CERTIFICATE_PRODUCT_UNKNOWN</c> when the account does not sell the
    /// product, or the code of a failed listing.
    /// </returns>
    public async Task<Result<CertificateActivationDto>> HandleAsync(ActivateCertificateServiceCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        // The service belongs to the Services module, so it is asked through its query.
        var service = await _bus.FindServiceBriefAsync(cmd.ServiceId, ct);
        if (service is null)
        {
            return Result<CertificateActivationDto>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        }

        if (service.Status is not ServiceStatus.Pending)
        {
            return Result<CertificateActivationDto>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_PENDING);
        }

        if (string.IsNullOrWhiteSpace(cmd.ProductCode))
        {
            return Result<CertificateActivationDto>.FailureCode(HostpanelErrorCodes.PRODUCT_PACKAGE_MISSING);
        }

        // A certificate product names an authority's product, which exists on one account: the operator chose it on the product.
        // A product saved before it could name one falls back to its server group.
        if (cmd.CertificateServerId is null && cmd.ServerGroupId is null)
        {
            return Result<CertificateActivationDto>.FailureCode(HostpanelErrorCodes.PRODUCT_SERVER_GROUP_REQUIRED);
        }

        var existing = await _context.CertificateOrders.FirstOrDefaultAsync(o => o.ServiceId == service.Id, ct);
        if (existing is null)
        {
            var chosen = await ResolveServerAsync(cmd, ct);
            if (chosen.IsFailure)
            {
                return Result<CertificateActivationDto>.FailureCode(chosen.ErrorCode!);
            }

            var server = chosen.Value!;
            var product = await _catalog.FindAsync(server, cmd.ProductCode.Trim(), ct);
            if (product.IsFailure)
            {
                return Result<CertificateActivationDto>.FailureCode(product.ErrorCode!);
            }

            existing = CertificateOrder.Create(service.Id, server.Id, product.Value!.Id, TermFor(service.BillingCycle, product.Value), _clock.UtcNow);
            _context.CertificateOrders.Add(existing);
            await _context.SaveChangesAsync(ct);
        }

        // The service's reference is the host's own key of the certificate; the authority's order reference lives on the certificate.
        _logger.LogInformation("The certificate of service {ServiceId} is recorded on server {ServerId} and awaits its CSR.", service.Id, existing.ServerId);
        return Result<CertificateActivationDto>.Success(new CertificateActivationDto(existing.ServerId, existing.ServiceReference));
    }

    /// <summary>
    /// Finds the authority account a certificate is ordered on: the one the product names, which must still exist and be served
    /// by a certificate plugin, otherwise one picked from the product's server group.
    /// </summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account, or <c>NO_ELIGIBLE_SERVER</c> or <c>SERVER_NOT_CERTIFICATE</c>.</returns>
    private async Task<Result<ServerConnectionDto>> ResolveServerAsync(ActivateCertificateServiceCommand cmd, CancellationToken ct)
    {
        if (cmd.CertificateServerId is { } serverId)
        {
            var named = await _bus.FindServerAsync(serverId, ct);
            if (named is null)
            {
                return Result<ServerConnectionDto>.FailureCode(HostpanelErrorCodes.NO_ELIGIBLE_SERVER);
            }

            return _gateways.IsCertificateServer(named)
                ? Result<ServerConnectionDto>.Success(named)
                : Result<ServerConnectionDto>.FailureCode(HostpanelErrorCodes.SERVER_NOT_CERTIFICATE);
        }

        var picked = await _servers.SelectFromGroupAsync(cmd.ServerGroupId!.Value, await _gateways.SupportedModulesAsync(ct), ct);
        return picked is null
            ? Result<ServerConnectionDto>.FailureCode(HostpanelErrorCodes.NO_ELIGIBLE_SERVER)
            : Result<ServerConnectionDto>.Success(picked);
    }

    /// <summary>Picks the term: the billing cycle's when the product sells it, otherwise the product's shortest.</summary>
    /// <param name="cycle">The service's billing cycle.</param>
    /// <param name="product">The product.</param>
    /// <returns>The term in months.</returns>
    private static int TermFor(BillingCycle cycle, CertificateProductDto product)
    {
        var wanted = cycle is BillingCycle.Biennial ? 24 : DefaultTermMonths;
        if (product.TermsMonths.Contains(wanted) || product.TermsMonths.Count == 0)
        {
            return wanted;
        }

        return product.TermsMonths.Min();
    }
}
