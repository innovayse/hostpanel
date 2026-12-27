using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Clients.Commands.CancelInvitation;

/// <summary>Deletes an unaccepted invitation, so its link is refused and the address can be invited again at once.</summary>
public sealed class CancelInvitationHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Records the activity log line for this action, saved with the removal it describes.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="activity">Records the activity log line for this action, saved with the removal it describes.</param>
    public CancelInvitationHandler(IHostpanelDbContext context, IActivityLogger activity)
    {
        _context = context;
        _activity = activity;
    }

    /// <summary>Withdraws the invitation.</summary>
    /// <param name="cmd">The account and the invitation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, with an activity log line for the client; <c>INVITATION_NOT_FOUND</c> when the account has no such
    /// invitation; <c>INVITATION_ALREADY_ACCEPTED</c> when it was already used.
    /// </returns>
    public async Task<Result> HandleAsync(CancelInvitationCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        // Matched on the account too: another account's invitation answers exactly like a missing one.
        var invitation = await _context.Invitations.FirstOrDefaultAsync(
            i => i.Id == cmd.InvitationId && i.ClientId == cmd.ClientId, ct);
        if (invitation is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.INVITATION_NOT_FOUND);
        }

        if (invitation.IsAccepted)
        {
            return Result.FailureCode(HostpanelErrorCodes.INVITATION_ALREADY_ACCEPTED);
        }

        _context.Invitations.Remove(invitation);

        // Names the client only, never the invited address, as the invite line does.
        await _activity.RecordAsync(new ActivityLogEntry(cmd.ClientId, $"Cancelled Invitation - Client ID: {cmd.ClientId}"), ct);
        await _context.SaveChangesAsync(ct);

        return Result.Success();
    }
}
