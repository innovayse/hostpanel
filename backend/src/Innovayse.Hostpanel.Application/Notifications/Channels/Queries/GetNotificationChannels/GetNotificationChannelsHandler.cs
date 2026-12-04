using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Queries.GetNotificationChannels;

/// <summary>Handles <see cref="GetNotificationChannelsQuery"/>.</summary>
public sealed class GetNotificationChannelsHandler
{
    /// <summary>The data context the choices are read from.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Finds and activates the channel plugins.</summary>
    private readonly INotificationChannelResolver _channels;

    /// <summary>Initializes a new instance of the <see cref="GetNotificationChannelsHandler"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="channels">Finds and activates the channel plugins.</param>
    public GetNotificationChannelsHandler(IHostpanelDbContext context, INotificationChannelResolver channels)
    {
        _context = context;
        _channels = channels;
    }

    /// <summary>Reads the channels.</summary>
    /// <param name="query">The query.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The kinds, the languages and every installed channel, in plugin id order.</returns>
    public async Task<Result<NotificationChannelsDto>> HandleAsync(GetNotificationChannelsQuery query, CancellationToken ct)
    {
        _ = query;

        var subscriptions = await _context.NotificationChannelSubscriptions
            .AsNoTracking()
            .ToDictionaryAsync(s => s.PluginId, StringComparer.Ordinal, ct);

        var channels = new List<NotificationChannelDto>();
        foreach (var channel in _channels.ListInstalled())
        {
            var available = await _channels.ActivateAsync(channel.PluginId, ct) is not null;
            subscriptions.TryGetValue(channel.PluginId, out var chosen);
            channels.Add(new NotificationChannelDto(
                channel.PluginId,
                channel.Name,
                available,
                chosen?.Locale ?? NotificationChannelCatalogue.DefaultLocale,
                chosen?.EventKinds.Where(NotificationChannelCatalogue.IsStaffKind).ToList() ?? [],
                chosen?.ClientAddressKind,
                chosen?.ClientEventKinds.Where(NotificationChannelCatalogue.IsClientKind).ToList() ?? []));
        }

        return Result.Success(new NotificationChannelsDto(
            NotificationChannelCatalogue.StaffKinds,
            NotificationChannelCatalogue.Locales,
            channels,
            NotificationChannelCatalogue.ClientKinds));
    }
}
