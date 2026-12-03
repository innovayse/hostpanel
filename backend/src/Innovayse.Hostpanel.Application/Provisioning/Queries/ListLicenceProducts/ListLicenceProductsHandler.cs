using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.ListLicenceProducts;

/// <summary>Handles <see cref="ListLicenceProductsQuery"/>.</summary>
public sealed class ListLicenceProductsHandler
{
    /// <summary>Finds a licence reseller account.</summary>
    private readonly LicenceServerResolver _servers;

    /// <summary>Creates the gateway for the account.</summary>
    private readonly ILicenceGatewayFactory _gateways;

    /// <summary>Records a refused or failed vendor call without putting its detail on the wire.</summary>
    private readonly ILogger<ListLicenceProductsHandler> _logger;

    /// <summary>Initializes a new instance of the <see cref="ListLicenceProductsHandler"/> class.</summary>
    /// <param name="servers">Finds a licence reseller account.</param>
    /// <param name="gateways">Creates the gateway for the account.</param>
    /// <param name="logger">Records a refused or failed vendor call without putting its detail on the wire.</param>
    public ListLicenceProductsHandler(LicenceServerResolver servers, ILicenceGatewayFactory gateways, ILogger<ListLicenceProductsHandler> logger)
    {
        _servers = servers;
        _gateways = gateways;
        _logger = logger;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The reseller account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The vendor's products, <c>SERVER_NOT_FOUND</c>, <c>SERVER_NOT_LICENCE</c>, a panel code or <c>SERVICE_LICENCE_UPSTREAM_FAILED</c>.</returns>
    public async Task<Result<IReadOnlyList<LicenceProductDto>>> HandleAsync(ListLicenceProductsQuery query, CancellationToken ct)
    {
        var server = await _servers.ResolveAsync(query.ServerId, ct);
        if (server.IsFailure)
        {
            return Result<IReadOnlyList<LicenceProductDto>>.FailureCode(server.ErrorCode!);
        }

        return await PanelCall.RunAsync(
            () => _gateways.CreateFor(server.Value!).ListProductsAsync(ct),
            _logger, "Listing the products of a licence vendor", PanelCall.NoServiceId, server.Value!.Id, ct,
            HostpanelErrorCodes.SERVICE_LICENCE_UPSTREAM_FAILED);
    }
}
