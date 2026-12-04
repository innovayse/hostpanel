using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Application.Services.Queries.GetServiceOptions;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Services.Queries.GetMyServiceOptions;

/// <summary>
/// Handles <see cref="GetMyServiceOptionsQuery"/>: checks the caller owns the service, then reads its options through
/// the admin query, so both views read the same rows the same way.
/// </summary>
public sealed class GetMyServiceOptionsHandler
{
    /// <summary>Checks that a service belongs to the calling client.</summary>
    private readonly IServiceOwnership _ownership;

    /// <summary>Wolverine bus the read is dispatched through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Initializes the handler.</summary>
    /// <param name="ownership">Checks that a service belongs to the calling client.</param>
    /// <param name="bus">Wolverine bus the read is dispatched through.</param>
    public GetMyServiceOptionsHandler(IServiceOwnership ownership, IMessageBus bus)
    {
        _ownership = ownership;
        _bus = bus;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The service to read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The service's options, or <c>SERVICE_NOT_FOUND</c> when the service is not the caller's.</returns>
    public async Task<Result<IReadOnlyList<ServiceOptionDto>>> HandleAsync(GetMyServiceOptionsQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var owned = await _ownership.RequireOwnedByCallerAsync(query.ServiceId, ct);
        if (owned.IsFailure)
        {
            return Result<IReadOnlyList<ServiceOptionDto>>.FailureCode(owned.ErrorCode!);
        }

        return await _bus.InvokeAsync<Result<IReadOnlyList<ServiceOptionDto>>>(new GetServiceOptionsQuery(query.ServiceId), ct);
    }
}
