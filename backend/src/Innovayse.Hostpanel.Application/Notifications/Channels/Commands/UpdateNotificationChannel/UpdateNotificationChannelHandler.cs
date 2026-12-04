using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.UpdateNotificationChannel;

/// <summary>Handles <see cref="UpdateNotificationChannelCommand"/>: creates or replaces the channel's choice.</summary>
public sealed class UpdateNotificationChannelHandler
{
    /// <summary>The data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Lists the installed channels.</summary>
    private readonly INotificationChannelResolver _channels;

    /// <summary>Initializes a new instance of the <see cref="UpdateNotificationChannelHandler"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="channels">Lists the installed channels.</param>
    public UpdateNotificationChannelHandler(IHostpanelDbContext context, INotificationChannelResolver channels)
    {
        _context = context;
        _channels = channels;
    }

    /// <summary>Saves the choice.</summary>
    /// <param name="cmd">The command.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success; <c>NOTIFICATION_CHANNEL_NOT_FOUND</c> when no installed channel has that id.</returns>
    public async Task<Result> HandleAsync(UpdateNotificationChannelCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        if (!_channels.ListInstalled().Any(c => string.Equals(c.PluginId, cmd.PluginId, StringComparison.Ordinal)))
        {
            return Result.FailureCode(HostpanelErrorCodes.NOTIFICATION_CHANNEL_NOT_FOUND);
        }

        var subscription = await _context.NotificationChannelSubscriptions
            .FirstOrDefaultAsync(s => s.PluginId == cmd.PluginId, ct);
        if (subscription is null)
        {
            subscription = NotificationChannelSubscription.Create(cmd.PluginId, cmd.Locale, cmd.EventKinds);
            _context.NotificationChannelSubscriptions.Add(subscription);
        }
        else
        {
            subscription.Update(cmd.Locale, cmd.EventKinds);
        }

        subscription.UpdateClientDelivery(cmd.ClientAddressKind, cmd.ClientEventKinds ?? []);

        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
