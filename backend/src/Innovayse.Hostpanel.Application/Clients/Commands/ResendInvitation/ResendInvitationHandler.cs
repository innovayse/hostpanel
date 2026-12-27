using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Clients.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Clients.Commands.ResendInvitation;

/// <summary>
/// Reissues an unaccepted invitation (new token and expiry, so the earlier link stops working) and mails it again.
/// </summary>
public sealed class ResendInvitationHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the owner and any existing account with the invited address.</summary>
    private readonly IIdentityProvider _identity;

    /// <summary>Wolverine message bus, for sending the invitation email.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Where the client portal lives, for the link in the invitation mail.</summary>
    private readonly IOptions<ClientPortalOptions> _clientPortal;

    /// <summary>The source of the current moment.</summary>
    private readonly IClock _clock;

    /// <summary>Records the activity log line for this action, saved with the change it describes.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="identity">Reads the owner and any existing account with the invited address.</param>
    /// <param name="bus">Wolverine message bus, for sending the invitation email.</param>
    /// <param name="clientPortal">Where the client portal lives, for the link in the invitation mail.</param>
    /// <param name="clock">The source of the current moment.</param>
    /// <param name="activity">Records the activity log line for this action, saved with the change it describes.</param>
    public ResendInvitationHandler(
        IHostpanelDbContext context,
        IIdentityProvider identity,
        IMessageBus bus,
        IOptions<ClientPortalOptions> clientPortal,
        IClock clock,
        IActivityLogger activity)
    {
        _context = context;
        _identity = identity;
        _bus = bus;
        _clientPortal = clientPortal;
        _clock = clock;
        _activity = activity;
    }

    /// <summary>Mails the invitation again with a new link; an expired one is renewed.</summary>
    /// <param name="cmd">The account and the invitation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success, with an activity log line for the client; <c>INVITATION_NOT_FOUND</c> when the account has no such
    /// invitation; <c>INVITATION_ALREADY_ACCEPTED</c>, <c>USER_ALREADY_LINKED</c>,
    /// <c>INVITATION_ALREADY_PENDING</c> (the address has another live invitation), <c>CANNOT_INVITE_ACCOUNT_OWNER</c> (the
    /// address is the owner's by now), <c>CLIENT_NOT_FOUND</c> or
    /// <c>ACCOUNT_OWNER_NOT_FOUND</c>.
    /// </returns>
    public async Task<Result> HandleAsync(ResendInvitationCommand cmd, CancellationToken ct)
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

        var client = await _context.Clients
            .Include(c => c.Users)
            .FirstOrDefaultAsync(c => c.Id == cmd.ClientId, ct);
        if (client is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.CLIENT_NOT_FOUND);
        }

        var owner = await _identity.FindBySubjectAsync(client.UserId, ct);
        if (owner is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.ACCOUNT_OWNER_NOT_FOUND);
        }

        // The owner may have taken the invited address since: a link to join their own account is refused as at the invite.
        if (string.Equals(owner.Email, invitation.Email, StringComparison.OrdinalIgnoreCase))
        {
            return Result.FailureCode(HostpanelErrorCodes.CANNOT_INVITE_ACCOUNT_OWNER);
        }

        var existing = await _identity.FindByEmailAsync(invitation.Email, ct);
        if (existing is not null && client.Users.Any(u => u.UserId == existing.Subject))
        {
            return Result.FailureCode(HostpanelErrorCodes.USER_ALREADY_LINKED);
        }

        // Renewing an expired invitation must not leave the address with two live links.
        var now = _clock.UtcNow;
        var otherPending = await _context.Invitations.AnyAsync(
            i => i.Id != invitation.Id && i.ClientId == cmd.ClientId && i.Email == invitation.Email
                && i.AcceptedAt == null && i.ExpiresAt > now,
            ct);
        if (otherPending)
        {
            return Result.FailureCode(HostpanelErrorCodes.INVITATION_ALREADY_PENDING);
        }

        invitation.Reissue(now);

        // Names the client only, never the invited address, as the invite line does.
        await _activity.RecordAsync(new ActivityLogEntry(client.Id, $"Resent Invitation - Client ID: {client.Id}"), ct);
        await _context.SaveChangesAsync(ct);

        await InvitationMail.SendAsync(
            _context, _bus, _clientPortal.Value.BaseUrl, invitation, client, existing?.Language ?? owner.Language, ct);

        return Result.Success();
    }
}
