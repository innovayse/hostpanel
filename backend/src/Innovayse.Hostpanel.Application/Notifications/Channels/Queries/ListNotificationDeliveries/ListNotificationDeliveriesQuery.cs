using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications.Enums;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Queries.ListNotificationDeliveries;

/// <summary>One page of the notification delivery history, newest first.</summary>
/// <param name="Page">The 1-based page.</param>
/// <param name="PageSize">Rows per page.</param>
/// <param name="PluginId">Only this channel's rows, or <see langword="null"/> for every channel.</param>
/// <param name="Status">Only rows in this status, or <see langword="null"/> for every status.</param>
/// <param name="Search">Not supported and must be empty: the history is filtered, never searched, so a visitor's words are never matched.</param>
public sealed record ListNotificationDeliveriesQuery(
    int Page = 1,
    int PageSize = 25,
    string? PluginId = null,
    NotificationDeliveryStatus? Status = null,
    string? Search = null) : IListQuery;
