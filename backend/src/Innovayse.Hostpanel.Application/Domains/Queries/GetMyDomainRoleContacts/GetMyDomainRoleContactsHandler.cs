using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Domains.Common;
using Innovayse.Hostpanel.Application.Domains.Queries.GetDomainRoleContacts;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Domains.Queries.GetMyDomainRoleContacts;

/// <summary>
/// Reads the administrative, technical and financial contacts of one of the calling client's own domains, refusing every id that
/// is not theirs.
/// </summary>
/// <remarks>
/// The ownership check lives here so it travels with the message; the read itself is the same
/// <see cref="GetDomainRoleContactsQuery"/> the staff route dispatches.
/// </remarks>
public sealed class GetMyDomainRoleContactsHandler
{
    /// <summary>The rule that says a client may only touch their own domains.</summary>
    private readonly IDomainOwnership _ownership;

    /// <summary>Wolverine bus, used to reach the shared read once ownership is settled.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Initializes a new instance of <see cref="GetMyDomainRoleContactsHandler"/>.</summary>
    /// <param name="ownership">The rule that says a client may only touch their own domains.</param>
    /// <param name="bus">Wolverine bus, used to reach the shared read once ownership is settled.</param>
    public GetMyDomainRoleContactsHandler(IDomainOwnership ownership, IMessageBus bus)
    {
        _ownership = ownership;
        _bus = bus;
    }

    /// <summary>Handles <see cref="GetMyDomainRoleContactsQuery"/>.</summary>
    /// <param name="query">The query. It names no account: this reads the caller's own domain.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The contacts, each null until it is saved, or <c>DOMAIN_NOT_FOUND</c> when the domain is not the caller's.</returns>
    /// <exception cref="UnauthorizedAccessException">Thrown when the request carries no subject.</exception>
    public async Task<Result<DomainRoleContactsDto>> HandleAsync(GetMyDomainRoleContactsQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var ownershipOutcome = await _ownership.RequireOwnedByCallerAsync(query.DomainId, ct);
        if (ownershipOutcome.IsFailure)
        {
            return Result<DomainRoleContactsDto>.FailureCode(ownershipOutcome.ErrorCode!);
        }

        return await _bus.InvokeAsync<Result<DomainRoleContactsDto>>(new GetDomainRoleContactsQuery(query.DomainId), ct);
    }
}
