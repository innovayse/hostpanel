using Hostpanel.Sdk.Plugins.Notifications;

namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>
/// What this host sends to notification channels: the event kinds staff may choose (those the host raises today, for
/// staff) and the languages it writes messages in. The kinds are names of the SDK's <see cref="NotificationEventKinds"/>.
/// </summary>
public static class NotificationChannelCatalogue
{
    /// <summary>The language a channel without a choice is written in.</summary>
    public const string DefaultLocale = "en";

    /// <summary>Gets the kinds staff may choose for a channel, in the order the admin panel lists them.</summary>
    public static IReadOnlyList<string> StaffKinds { get; } =
    [
        NotificationEventKinds.OrderCreated,
        NotificationEventKinds.InvoicePaid,
        NotificationEventKinds.InvoiceOverdue,
        NotificationEventKinds.TicketOpened,
        NotificationEventKinds.TicketClientReplied,
        NotificationEventKinds.ServiceSuspended,
        NotificationEventKinds.ServiceProvisioningFailed,
        NotificationEventKinds.DomainRegistrationFailed,
        NotificationEventKinds.ContactMessage,
    ];

    /// <summary>
    /// Gets the kinds staff may choose to tell the client about through a channel, in the order the admin panel lists them.
    /// Each has a client text (<see cref="ClientTextKey"/>); a client is messaged only at an address they agreed to.
    /// </summary>
    public static IReadOnlyList<string> ClientKinds { get; } =
    [
        NotificationEventKinds.InvoicePaid,
        NotificationEventKinds.InvoiceOverdue,
        NotificationEventKinds.ServiceSuspended,
        NotificationEventKinds.TicketStaffReplied,
    ];

    /// <summary>Gets the languages messages can be written in; each has a <c>NotificationTexts</c> resource.</summary>
    public static IReadOnlyList<string> Locales { get; } = ["en", "ru", "hy", "de", "es"];

    /// <summary>Tells whether staff may choose a kind.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns><see langword="true"/> for a kind of <see cref="StaffKinds"/>.</returns>
    public static bool IsStaffKind(string kind) => StaffKinds.Contains(kind, StringComparer.Ordinal);

    /// <summary>Tells whether staff may choose a kind for clients.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns><see langword="true"/> for a kind of <see cref="ClientKinds"/>.</returns>
    public static bool IsClientKind(string kind) => ClientKinds.Contains(kind, StringComparer.Ordinal);

    /// <summary>Gets the <c>NotificationTexts</c> key of a kind's text for the client, which speaks to them rather than about them.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The key.</returns>
    public static string ClientTextKey(string kind) => "client." + kind;

    /// <summary>Tells whether messages can be written in a language.</summary>
    /// <param name="locale">The language.</param>
    /// <returns><see langword="true"/> for a language of <see cref="Locales"/>.</returns>
    public static bool IsLocale(string locale) => Locales.Contains(locale, StringComparer.Ordinal);
}
