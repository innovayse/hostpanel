using Innovayse.Hostpanel.Application.Clients.Common.Enums;
using Innovayse.Hostpanel.Application.Clients.Queries.GetClientPhone;
using Innovayse.Hostpanel.Application.Clients.Queries.GetContactNotificationEmails;
using Innovayse.Hostpanel.Shared.Models;
using Wolverine;

namespace Innovayse.Hostpanel.Application.Clients.Extensions;

/// <summary>
/// The shape other modules ask <see cref="GetContactNotificationEmailsQuery"/> and <see cref="GetClientPhoneQuery"/> in, so a
/// sender reaches a client and its contacts without reading the Clients tables.
/// </summary>
public static class ContactNotificationBusExtensions
{
    /// <summary>The addresses of a client's additional contacts who want a kind of email.</summary>
    /// <param name="bus">The Wolverine bus to dispatch the query through.</param>
    /// <param name="clientId">The client record's id.</param>
    /// <param name="topic">The kind of email being sent.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The distinct addresses, none when no contact wants that kind of email.</returns>
    public static async Task<IReadOnlyList<string>> ListContactNotificationEmailsAsync(
        this IMessageBus bus, int clientId, ContactNotification topic, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(bus);

        var result = await bus.InvokeAsync<Result<IReadOnlyList<string>>>(new GetContactNotificationEmailsQuery(clientId, topic), ct);

        return result.Value ?? [];
    }

    /// <summary>The phone number on a client record.</summary>
    /// <param name="bus">The Wolverine bus to dispatch the query through.</param>
    /// <param name="clientId">The client record's id.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The phone number, or <see langword="null"/> when the record has none or does not exist.</returns>
    public static async Task<string?> ReadClientPhoneAsync(this IMessageBus bus, int clientId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(bus);

        var result = await bus.InvokeAsync<Result<string?>>(new GetClientPhoneQuery(clientId), ct);

        return result.Value;
    }
}
