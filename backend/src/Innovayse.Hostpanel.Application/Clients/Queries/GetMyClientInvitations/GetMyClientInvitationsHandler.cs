using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Clients.Queries.GetClientInvitations;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Clients.Queries.GetMyClientInvitations;

/// <summary>Resolves the caller's client record, then lists its unaccepted invitations.</summary>
public sealed class GetMyClientInvitationsHandler
{
    /// <summary>Wolverine bus the read is dispatched through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Resolves the account the caller acts for (the owner only).</summary>
    private readonly IClientAccess _access;

    /// <summary>Initializes the handler.</summary>
    /// <param name="bus">Wolverine bus the read is dispatched through.</param>
    /// <param name="access">Resolves the account the caller acts for (the owner only).</param>
    public GetMyClientInvitationsHandler(IMessageBus bus, IClientAccess access)
    {
        _bus = bus;
        _access = access;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query; it carries nothing.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The account's unaccepted invitations, or <c>CLIENT_PROFILE_NOT_FOUND</c>.</returns>
    public async Task<Result<IReadOnlyList<PendingInvitationDto>>> HandleAsync(
        GetMyClientInvitationsQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var clientId = await _access.RequireOwnClientIdAsync(ct);
        if (clientId.IsFailure)
        {
            return Result<IReadOnlyList<PendingInvitationDto>>.FailureCode(clientId.ErrorCode!);
        }

        return await _bus.InvokeAsync<Result<IReadOnlyList<PendingInvitationDto>>>(
            new GetClientInvitationsQuery(clientId.Value), ct);
    }
}
