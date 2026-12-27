using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Clients.Queries.GetClientInvitations;

/// <summary>Lists the invitations to a client account that nobody has accepted yet, expired ones marked.</summary>
public sealed class GetClientInvitationsHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The source of the current moment.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="clock">The source of the current moment.</param>
    public GetClientInvitationsHandler(IHostpanelDbContext context, IClock clock)
    {
        _context = context;
        _clock = clock;
    }

    /// <summary>Returns the account's unaccepted invitations, the latest to expire first.</summary>
    /// <param name="query">The query containing the client id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The invitations without their tokens, or <c>CLIENT_NOT_FOUND</c> when the id names no client.</returns>
    public async Task<Result<IReadOnlyList<PendingInvitationDto>>> HandleAsync(
        GetClientInvitationsQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!await _context.Clients.AnyAsync(c => c.Id == query.ClientId, ct))
        {
            return Result<IReadOnlyList<PendingInvitationDto>>.FailureCode(HostpanelErrorCodes.CLIENT_NOT_FOUND);
        }

        var invitations = await _context.Invitations.AsNoTracking()
            .Where(i => i.ClientId == query.ClientId && i.AcceptedAt == null)
            .OrderByDescending(i => i.ExpiresAt)
            .ToListAsync(ct);

        var now = _clock.UtcNow;
        IReadOnlyList<PendingInvitationDto> result = invitations
            .Select(i => new PendingInvitationDto(
                i.Id, i.Email, i.FirstName, i.LastName, (int)i.Permissions, i.CreatedAt, i.ExpiresAt, i.IsExpiredAt(now)))
            .ToList();

        return Result<IReadOnlyList<PendingInvitationDto>>.Success(result);
    }
}
