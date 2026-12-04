using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Certificates.Common;

/// <summary>Reads the products of an authority account, so a request is checked against the product it is ordered as.</summary>
public sealed class CertificateProductCatalog
{
    /// <summary>Creates the gateway for an authority account.</summary>
    private readonly ICertificateGatewayFactory _gateways;

    /// <summary>Logs a failed listing by ids only.</summary>
    private readonly ILogger<CertificateProductCatalog> _logger;

    /// <summary>Initializes a new instance of the <see cref="CertificateProductCatalog"/> class.</summary>
    /// <param name="gateways">Creates the gateway for an authority account.</param>
    /// <param name="logger">Logs a failed listing by ids only.</param>
    public CertificateProductCatalog(ICertificateGatewayFactory gateways, ILogger<CertificateProductCatalog> logger)
    {
        _gateways = gateways;
        _logger = logger;
    }

    /// <summary>Lists the products of an authority account.</summary>
    /// <param name="server">The authority account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The products, or the code of what failed.</returns>
    public Task<Result<IReadOnlyList<CertificateProductDto>>> ListAsync(ServerConnectionDto server, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(server);

        return PanelCall.RunAsync(
            () => _gateways.CreateFor(server).ListProductsAsync(ct),
            _logger, "Listing the products of a certificate authority", PanelCall.NoServiceId, server.Id, ct,
            HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);
    }

    /// <summary>Finds one product of an authority account.</summary>
    /// <param name="server">The authority account.</param>
    /// <param name="productCode">The product id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The product, <c>CERTIFICATE_PRODUCT_UNKNOWN</c> when the authority does not list it, or the code of what failed.</returns>
    public async Task<Result<CertificateProductDto>> FindAsync(ServerConnectionDto server, string productCode, CancellationToken ct)
    {
        var products = await ListAsync(server, ct);
        if (products.IsFailure)
        {
            return Result<CertificateProductDto>.FailureCode(products.ErrorCode!);
        }

        var product = products.Value!.FirstOrDefault(p => string.Equals(p.Id, productCode, StringComparison.Ordinal));
        return product is null
            ? Result<CertificateProductDto>.FailureCode(HostpanelErrorCodes.CERTIFICATE_PRODUCT_UNKNOWN)
            : Result<CertificateProductDto>.Success(product);
    }
}
