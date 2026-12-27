using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Notifications.Commands.SendEmail;
using Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;
using Innovayse.Hostpanel.Application.Notifications.Seeding;
using Innovayse.Hostpanel.Domain.Clients;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Clients.Common;

/// <summary>Builds and sends the invitation mail, the one place the accept link is composed, for a first send and a resend.</summary>
public static class InvitationMail
{
    /// <summary>Seeds the template on first use and mails the invitee the link to accept the invitation.</summary>
    /// <param name="context">The module's data context, for seeding the template.</param>
    /// <param name="bus">Wolverine message bus the mail is sent through.</param>
    /// <param name="portalBaseUrl">Where the client portal lives.</param>
    /// <param name="invitation">The saved invitation whose current token the link carries.</param>
    /// <param name="client">The account the invitee is invited to.</param>
    /// <param name="language">The language to write in.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the mail has been handed over.</returns>
    public static async Task SendAsync(
        IHostpanelDbContext context,
        IMessageBus bus,
        string portalBaseUrl,
        Invitation invitation,
        Client client,
        string? language,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(invitation);
        ArgumentNullException.ThrowIfNull(client);

        await UserInviteTemplateSeeder.EnsureSeededAsync(context, ct);

        var inviteLink = $"{portalBaseUrl}/accept-invite?token={Uri.EscapeDataString(invitation.Token)}";

        // No idempotency key: this runs inside the caller's request and is never replayed by a queue, and a
        // repeated request is a deliberate new mail.
        await bus.InvokeAsync(new SendEmailCommand(
            invitation.Email,
            language,
            UserInviteTemplateSeeder.Slug,
            new UserInviteTemplateModel(inviteLink, $"{client.FirstName} {client.LastName}", invitation.FirstName)), ct);
    }
}
