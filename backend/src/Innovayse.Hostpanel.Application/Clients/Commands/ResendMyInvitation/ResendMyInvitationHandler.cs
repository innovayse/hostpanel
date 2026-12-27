using Innovayse.Hostpanel.Application.Clients.Commands.ResendInvitation;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Clients.Commands.ResendMyInvitation;

/// <summary>Resolves the caller's client record, then dispatches <see cref="ResendInvitationCommand"/> for it.</summary>
public sealed class ResendMyInvitationHandler
{
    /// <summary>Wolverine bus the underlying command is dispatched through.</summary>
    private readonly IMessageBus _bus;

    /// <summary>Resolves the account the caller acts for (the owner only).</summary>
    private readonly IClientAccess _access;

    /// <summary>Initializes the handler.</summary>
    /// <param name="bus">Wolverine bus the underlying command is dispatched through.</param>
    /// <param name="access">Resolves the account the caller acts for (the owner only).</param>
    public ResendMyInvitationHandler(IMessageBus bus, IClientAccess access)
    {
        _bus = bus;
        _access = access;
    }

    /// <summary>Mails an invitation of the caller's own account.</summary>
    /// <param name="cmd">The invitation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whatever <see cref="ResendInvitationCommand"/> answers, or <c>CLIENT_PROFILE_NOT_FOUND</c>.</returns>
    public async Task<Result> HandleAsync(ResendMyInvitationCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var clientId = await _access.RequireOwnClientIdAsync(ct);
        if (clientId.IsFailure)
        {
            return Result.FailureCode(clientId.ErrorCode!);
        }

        return await _bus.InvokeAsync<Result>(new ResendInvitationCommand(clientId.Value, cmd.InvitationId), ct);
    }
}
