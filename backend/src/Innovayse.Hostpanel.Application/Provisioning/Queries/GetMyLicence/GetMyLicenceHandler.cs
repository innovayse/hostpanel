using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Queries.GetMyLicence;

/// <summary>Handles <see cref="GetMyLicenceQuery"/>.</summary>
public sealed class GetMyLicenceHandler
{
    /// <summary>Refuses a service the caller does not own.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Reads and moves licences.</summary>
    private readonly LicenceOperations _licences;

    /// <summary>Initializes a new instance of the <see cref="GetMyLicenceHandler"/> class.</summary>
    /// <param name="ownership">Refuses a service the caller does not own.</param>
    /// <param name="licences">Reads and moves licences.</param>
    public GetMyLicenceHandler(IServiceOwnership ownership, LicenceOperations licences)
    {
        _ownership = ownership;
        _licences = licences;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence, or the code of the refusal (<c>SERVICE_NOT_FOUND</c> also answers a service that is not the caller's).</returns>
    public async Task<Result<LicenceDto>> HandleAsync(GetMyLicenceQuery query, CancellationToken ct)
    {
        var ownership = await _ownership.RequireOwnedByCallerAsync(query.ServiceId, ct);
        if (ownership.IsFailure)
        {
            return Result<LicenceDto>.FailureCode(ownership.ErrorCode!);
        }

        return await _licences.GetAsync(query.ServiceId, ct);
    }
}
