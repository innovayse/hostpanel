using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Notifications;

/// <summary>
/// What staff chose for one notification channel plugin: which event kinds it receives and the language its messages
/// are written in. One row per plugin, in the <c>NotificationChannelSubscriptions</c> table. A channel without a row
/// receives nothing, so installing a channel never starts sending before staff choose.
/// </summary>
public sealed class NotificationChannelSubscription : BaseEntity, IAggregateRoot
{
    /// <summary>The longest plugin id.</summary>
    public const int PluginIdMaxLength = 100;

    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private NotificationChannelSubscription() { }

    /// <summary>Gets the id of the channel plugin.</summary>
    public string PluginId { get; private set; } = string.Empty;

    /// <summary>Gets the language the channel's messages are written in.</summary>
    public string Locale { get; private set; } = string.Empty;

    /// <summary>Gets the event kinds the channel receives, each once, in a stable order.</summary>
    public List<string> EventKinds { get; private set; } = [];

    /// <summary>
    /// Gets which of a client's addresses the channel reaches clients at, or <see langword="null"/> when it sends nothing
    /// to clients. Staff choose it, because only they know what the channel can send (text messages to a phone, say).
    /// </summary>
    public NotificationAddressKind? ClientAddressKind { get; private set; }

    /// <summary>Gets the event kinds the channel tells the client about, each once, in a stable order; empty without <see cref="ClientAddressKind"/>.</summary>
    public List<string> ClientEventKinds { get; private set; } = [];

    /// <summary>Creates the choice of one channel.</summary>
    /// <param name="pluginId">The channel plugin.</param>
    /// <param name="locale">The language.</param>
    /// <param name="eventKinds">The kinds it receives.</param>
    /// <returns>A new, unsaved subscription.</returns>
    /// <exception cref="ArgumentException">The plugin id or the locale is empty.</exception>
    public static NotificationChannelSubscription Create(string pluginId, string locale, IEnumerable<string> eventKinds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pluginId.Length, PluginIdMaxLength, nameof(pluginId));

        var subscription = new NotificationChannelSubscription { PluginId = pluginId };
        subscription.Update(locale, eventKinds);
        return subscription;
    }

    /// <summary>Replaces the choice.</summary>
    /// <param name="locale">The language.</param>
    /// <param name="eventKinds">The kinds it receives; repeats are kept once.</param>
    /// <exception cref="ArgumentException">The locale is empty or a kind is empty.</exception>
    public void Update(string locale, IEnumerable<string> eventKinds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(locale);
        ArgumentNullException.ThrowIfNull(eventKinds);

        var kinds = eventKinds.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        if (kinds.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("An event kind is empty.", nameof(eventKinds));
        }

        Locale = locale;
        EventKinds = kinds;
    }

    /// <summary>Replaces what the channel sends to clients.</summary>
    /// <param name="addressKind">The kind of client address it reaches, or <see langword="null"/> for none.</param>
    /// <param name="clientEventKinds">The kinds it tells clients about; repeats are kept once. Ignored without an address kind.</param>
    /// <exception cref="ArgumentException">A kind is empty, or the address kind is not defined.</exception>
    public void UpdateClientDelivery(NotificationAddressKind? addressKind, IEnumerable<string> clientEventKinds)
    {
        ArgumentNullException.ThrowIfNull(clientEventKinds);
        if (addressKind is { } kind && !Enum.IsDefined(kind))
        {
            throw new ArgumentException("The address kind is not a defined value.", nameof(addressKind));
        }

        var kinds = addressKind is null
            ? []
            : clientEventKinds.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        if (kinds.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("An event kind is empty.", nameof(clientEventKinds));
        }

        ClientAddressKind = addressKind;
        ClientEventKinds = kinds;
    }

    /// <summary>Tells whether the channel tells clients about a kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns><see langword="true"/> when chosen and the channel reaches clients.</returns>
    public bool ReceivesForClient(string kind) => ClientAddressKind is not null && ClientEventKinds.Contains(kind, StringComparer.Ordinal);

    /// <summary>Tells whether the channel receives a kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns><see langword="true"/> when chosen.</returns>
    public bool Receives(string kind) => EventKinds.Contains(kind, StringComparer.Ordinal);
}
