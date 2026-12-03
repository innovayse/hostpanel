using System.Globalization;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Notifications.Channels.Commands.DispatchNotificationsNow;
using Innovayse.Hostpanel.Application.Notifications.Common;
using Innovayse.Hostpanel.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>
/// Writes the <see cref="NotificationDelivery"/> rows one event owes the channels that receive its kind, one per channel,
/// with the text rendered in each channel's language, then starts a dispatch pass. The dispatcher delivers them in the
/// background, so writing here never waits on a channel.
/// </summary>
/// <remarks>
/// It is called from handlers of durable domain events and from the contact form. The message id is derived from the
/// kind and the event's natural key only, so an event handled twice (a redelivered envelope) finds its rows and writes
/// nothing: the unique index on event id and plugin is the last guard, and a lost race there fails the save, whose
/// retry then finds the row.
/// </remarks>
public sealed class NotificationOutbox
{
    /// <summary>How many hex characters of the hash the message id keeps after the kind.</summary>
    private const int HashLength = 40;

    /// <summary>The data context the rows are written through.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The bus the dispatch pass is started on.</summary>
    private readonly IMessageBus _bus;

    /// <summary>The clock the rows are due from.</summary>
    private readonly IClock _clock;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<NotificationOutbox> _logger;

    /// <summary>Initializes a new instance of the <see cref="NotificationOutbox"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="bus">The bus the dispatch pass is started on.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="logger">Structured logger.</param>
    public NotificationOutbox(
        IHostpanelDbContext context, IMessageBus bus, IClock clock, ILogger<NotificationOutbox> logger)
    {
        _context = context;
        _bus = bus;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Builds the stable message id of an event.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="naturalKey">The natural key of the event.</param>
    /// <returns>The kind, a colon and a hash of both, at most 105 characters of the SDK's event id alphabet.</returns>
    public static string EventIdFor(string kind, string naturalKey)
    {
        ArgumentNullException.ThrowIfNull(kind);
        ArgumentNullException.ThrowIfNull(naturalKey);
        return kind + ":" + EmailIdempotencyKey.ForParts("notification", kind, naturalKey)[..HashLength];
    }

    /// <summary>Builds the stable message id of a client message; never equal to the staff message's id of the same event.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="clientId">The client.</param>
    /// <param name="naturalKey">The natural key of the event.</param>
    /// <returns>The kind, a colon and a hash of the audience, the client and the key.</returns>
    public static string ClientEventIdFor(string kind, int clientId, string naturalKey)
    {
        ArgumentNullException.ThrowIfNull(kind);
        ArgumentNullException.ThrowIfNull(naturalKey);
        var client = clientId.ToString(CultureInfo.InvariantCulture);
        return kind + ":" + EmailIdempotencyKey.ForParts("notification-client", kind, client, naturalKey)[..HashLength];
    }

    /// <summary>Writes the rows an event owes and starts a dispatch pass.</summary>
    /// <param name="notice">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How many rows were written; 0 when no channel receives the kind or the event was already written.</returns>
    public async Task<int> EnqueueAsync(ChannelNotice notice, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(notice);

        var subscriptions = await _context.NotificationChannelSubscriptions
            .AsNoTracking()
            .Where(s => s.EventKinds.Contains(notice.Kind))
            .ToListAsync(ct);
        if (subscriptions.Count == 0)
        {
            return 0;
        }

        var eventId = EventIdFor(notice.Kind, notice.NaturalKey);
        var existing = await _context.NotificationDeliveries
            .AsNoTracking()
            .Where(d => d.EventId == eventId)
            .Select(d => d.PluginId)
            .ToListAsync(ct);

        var now = _clock.UtcNow;
        var written = 0;
        foreach (var subscription in subscriptions.Where(s => !existing.Contains(s.PluginId, StringComparer.Ordinal)))
        {
            var values = notice.TextValues.ToArray();
            var text = NotificationTextRenderer.Render(notice.Kind, subscription.Locale, values);
            _context.NotificationDeliveries.Add(NotificationDelivery.Create(
                eventId,
                subscription.PluginId,
                notice.Kind,
                subscription.Locale,
                text,
                notice.Reference,
                notice.AdminPath,
                notice.OccurredAt,
                now));
            written++;
        }

        if (written == 0)
        {
            return 0;
        }

        await _context.SaveChangesAsync(ct);
        await KickAsync();
        return written;
    }

    /// <summary>
    /// Writes the rows a client event owes the channels that tell clients about its kind, one per channel whose address
    /// kind the client agreed to be reached at, then starts a dispatch pass. Without that consent nothing is written; the
    /// dispatcher asks again before each attempt, so a later opt-out still stops the message.
    /// </summary>
    /// <param name="notice">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How many rows were written.</returns>
    public async Task<int> EnqueueForClientAsync(ClientChannelNotice notice, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(notice);

        var subscriptions = await _context.NotificationChannelSubscriptions
            .AsNoTracking()
            .Where(s => s.ClientAddressKind != null && s.ClientEventKinds.Contains(notice.Kind))
            .ToListAsync(ct);
        if (subscriptions.Count == 0)
        {
            return 0;
        }

        var consented = await _context.ClientNotificationConsents
            .AsNoTracking()
            .Where(c => c.ClientId == notice.ClientId && c.IsGranted)
            .Select(c => c.AddressKind)
            .ToListAsync(ct);
        var reachable = subscriptions.Where(s => consented.Contains(s.ClientAddressKind!.Value)).ToList();
        if (reachable.Count == 0)
        {
            return 0;
        }

        var eventId = ClientEventIdFor(notice.Kind, notice.ClientId, notice.NaturalKey);
        var existing = await _context.NotificationDeliveries
            .AsNoTracking()
            .Where(d => d.EventId == eventId)
            .Select(d => d.PluginId)
            .ToListAsync(ct);

        var now = _clock.UtcNow;
        var written = 0;
        foreach (var subscription in reachable.Where(s => !existing.Contains(s.PluginId, StringComparer.Ordinal)))
        {
            var text = NotificationTextRenderer.Render(
                NotificationChannelCatalogue.ClientTextKey(notice.Kind), subscription.Locale, notice.TextValues.ToArray());
            _context.NotificationDeliveries.Add(NotificationDelivery.CreateForClient(
                eventId,
                subscription.PluginId,
                notice.Kind,
                subscription.Locale,
                text,
                notice.Reference,
                notice.ClientId,
                subscription.ClientAddressKind!.Value,
                notice.OccurredAt,
                now));
            written++;
        }

        if (written == 0)
        {
            return 0;
        }

        await _context.SaveChangesAsync(ct);
        await KickAsync();
        return written;
    }

    /// <summary>Starts one extra dispatch pass; best effort, since the scheduled pass delivers the rows anyway.</summary>
    /// <returns>A task that completes once the command is handed to the bus or the failure logged.</returns>
    private async Task KickAsync()
    {
        try
        {
            await _bus.PublishAsync(new DispatchNotificationsNowCommand());
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Kicking the notification dispatch failed after the rows were saved.");
        }
    }
}
