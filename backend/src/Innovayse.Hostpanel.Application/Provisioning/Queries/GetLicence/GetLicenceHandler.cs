using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.GetLicence;

/// <summary>Handles <see cref="GetLicenceQuery"/>.</summary>
public sealed class GetLicenceHandler
{
    /// <summary>Reads and moves licences.</summary>
    private readonly LicenceOperations _licences;

    /// <summary>Initializes a new instance of the <see cref="GetLicenceHandler"/> class.</summary>
    /// <param name="licences">Reads and moves licences.</param>
    public GetLicenceHandler(LicenceOperations licences)
    {
        _licences = licences;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence, or the code of the refusal (<c>SERVICE_NOT_FOUND</c> also answers a service that is not the caller's).</returns>
    public async Task<Result<LicenceDto>> HandleAsync(GetLicenceQuery query, CancellationToken ct)
    {
        return await _licences.GetAsync(query.ServiceId, ct);
    }
}
