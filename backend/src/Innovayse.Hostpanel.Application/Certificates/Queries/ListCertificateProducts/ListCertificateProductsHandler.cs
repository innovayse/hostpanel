using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Extensions;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Certificates.Queries.ListCertificateProducts;

/// <summary>Lists the products of a certificate authority account for staff.</summary>
public sealed class ListCertificateProductsHandler
{
    /// <summary>Reads the server from the Admin module.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Tells whether a server is an authority account.</summary>
    private readonly ICertificateGatewayFactory _gateways;

    /// <summary>Reads the products.</summary>
    private readonly CertificateProductCatalog _catalog;

    /// <summary>Initializes a new instance of <see cref="ListCertificateProductsHandler"/>.</summary>
    /// <param name="bus">Reads the server from the Admin module.</param>
    /// <param name="gateways">Tells whether a server is an authority account.</param>
    /// <param name="catalog">Reads the products.</param>
    public ListCertificateProductsHandler(IMessageBus bus, ICertificateGatewayFactory gateways, CertificateProductCatalog catalog)
    {
        _bus = bus;
        _gateways = gateways;
        _catalog = catalog;
    }

    /// <summary>Handles <see cref="ListCertificateProductsQuery"/>.</summary>
    /// <param name="query">The query.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The products, or <c>SERVER_NOT_FOUND</c>, <c>SERVER_NOT_CERTIFICATE</c>, a <c>PANEL_*</c> code or <c>SERVICE_CERTIFICATE_UPSTREAM_FAILED</c>.</returns>
    public async Task<Result<IReadOnlyList<CertificateProductDto>>> HandleAsync(ListCertificateProductsQuery query, CancellationToken ct)
    {
        var server = await _bus.FindServerAsync(query.ServerId, ct);
        if (server is null)
        {
            return Result<IReadOnlyList<CertificateProductDto>>.FailureCode(HostpanelErrorCodes.SERVER_NOT_FOUND);
        }

        return _gateways.IsCertificateServer(server)
            ? await _catalog.ListAsync(server, ct)
            : Result<IReadOnlyList<CertificateProductDto>>.FailureCode(HostpanelErrorCodes.SERVER_NOT_CERTIFICATE);
    }
}
