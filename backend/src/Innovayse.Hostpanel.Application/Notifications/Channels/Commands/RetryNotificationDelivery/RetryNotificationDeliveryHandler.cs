using System.Globalization;
using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Notifications.Channels.Commands.DispatchNotificationsNow;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Innovayse.Hostpanel.Shared.Infrastructure;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.RetryNotificationDelivery;

/// <summary>
/// Puts a failed notification delivery back in the queue with a fresh set of attempts, records the staff action in the
/// activity log, and starts a dispatch pass. A client message is still sent only if the client agrees when it is attempted.
/// </summary>
public sealed class RetryNotificationDeliveryHandler
{
    /// <summary>The data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Records the staff action.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>The bus the dispatch pass is started on.</summary>
    private readonly IMessageBus _bus;

    /// <summary>The clock.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes a new instance of the <see cref="RetryNotificationDeliveryHandler"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="activity">Records the staff action.</param>
    /// <param name="bus">The bus the dispatch pass is started on.</param>
    /// <param name="clock">The clock.</param>
    public RetryNotificationDeliveryHandler(IHostpanelDbContext context, IActivityLogger activity, IMessageBus bus, IClock clock)
    {
        _context = context;
        _activity = activity;
        _bus = bus;
        _clock = clock;
    }

    /// <summary>Handles the command.</summary>
    /// <param name="cmd">The delivery to retry.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Success; <c>NOTIFICATION_DELIVERY_NOT_FOUND</c> when no row has the id; <c>NOTIFICATION_DELIVERY_RETRY_CONFLICT</c>
    /// when the row is not failed, or another request changed it first.
    /// </returns>
    public async Task<Result> HandleAsync(RetryNotificationDeliveryCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var row = await _context.NotificationDeliveries.FirstOrDefaultAsync(d => d.Id == cmd.DeliveryId, ct);
        if (row is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.NOTIFICATION_DELIVERY_NOT_FOUND);
        }

        if (row.Status != NotificationDeliveryStatus.Failed)
        {
            return Result.FailureCode(HostpanelErrorCodes.NOTIFICATION_DELIVERY_RETRY_CONFLICT);
        }

        row.Retry(_clock.UtcNow);

        // Staged before the save so the line commits with the retry. Only the id, the kind and the channel: never the
        // text or a client's address.
        var description = string.Create(
            CultureInfo.InvariantCulture,
            $"Retried notification delivery #{row.Id} ({row.Kind}) on channel {row.PluginId}");
        await _activity.RecordAsync(new ActivityLogEntry(row.ClientId, description), ct);
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.FailureCode(HostpanelErrorCodes.NOTIFICATION_DELIVERY_RETRY_CONFLICT);
        }

        await _bus.PublishAsync(new DispatchNotificationsNowCommand());
        return Result.Success();
    }
}
