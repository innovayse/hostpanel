using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Innovayse.Hostpanel.Shared.Extensions;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Queries.ListNotificationDeliveries;

/// <summary>
/// Reads one page of the notification delivery history. The text of a website enquiry is never read out of the table:
/// it holds a visitor's words and address, which the history has no reason to show.
/// </summary>
public sealed class ListNotificationDeliveriesHandler
{
    /// <summary>The data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes a new instance of the <see cref="ListNotificationDeliveriesHandler"/> class.</summary>
    /// <param name="context">The data context.</param>
    public ListNotificationDeliveriesHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The page and the filters.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The page, newest first.</returns>
    public async Task<Result<PaginatedList<NotificationDeliveryDto>>> HandleAsync(
        ListNotificationDeliveriesQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var rows = _context.NotificationDeliveries.AsNoTracking();
        if (!string.IsNullOrEmpty(query.PluginId))
        {
            rows = rows.Where(d => d.PluginId == query.PluginId);
        }

        if (query.Status is { } status)
        {
            rows = rows.Where(d => d.Status == status);
        }

        // The id ends the order so a page never repeats or skips a row between requests.
        var ordered = rows.OrderByDescending(d => d.CreatedAt).ThenByDescending(d => d.Id);
        var total = await ordered.CountAsync(ct);
        var items = await ordered
            .Paginate(query.Page, query.PageSize)
            .Select(d => new NotificationDeliveryDto(
                d.Id,
                d.PluginId,
                d.Kind,
                d.Audience,
                d.ClientId,
                d.Locale,
                d.Kind == NotificationEventKinds.ContactMessage ? null : d.Text,
                d.Reference,
                d.Status,
                d.Attempts,
                d.LastErrorCode,
                d.OccurredAt,
                d.CreatedAt,
                d.NextAttemptAt,
                d.CompletedAt,
                d.Status == NotificationDeliveryStatus.Failed))
            .ToListAsync(ct);

        return Result<PaginatedList<NotificationDeliveryDto>>.Success(
            new PaginatedList<NotificationDeliveryDto>(items, total, query.Page, query.PageSize));
    }
}
