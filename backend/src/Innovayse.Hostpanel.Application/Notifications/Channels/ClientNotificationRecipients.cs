using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Notifications;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Notifications;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>
/// Finds the address a client message goes to, just before an attempt: only one the client currently agrees to be
/// reached at, read fresh, so an opt-out or a changed address applies to every message not yet sent. A consent covers
/// only the address it was given for: when the fingerprint of the client's current address is not the one the consent
/// kept, the message is skipped, whether or not the change has been handled yet. The address is never stored on the row
/// and never logged.
/// </summary>
public sealed class ClientNotificationRecipients
{
    /// <summary>Skip reason: the client has not agreed, or withdrew their agreement.</summary>
    public const string NoConsent = "client_no_consent";

    /// <summary>Skip reason: the client has no usable address of the kind.</summary>
    public const string NoAddress = "client_no_address";

    /// <summary>Skip reason: the client's address is not the one they agreed to be messaged at.</summary>
    public const string AddressChanged = "client_address_changed";

    /// <summary>The data context the consent is read from.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the client's current address and its fingerprint.</summary>
    private readonly ClientNotificationAddresses _addresses;

    /// <summary>Initializes a new instance of the <see cref="ClientNotificationRecipients"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="addresses">Reads the client's current address and its fingerprint.</param>
    public ClientNotificationRecipients(IHostpanelDbContext context, ClientNotificationAddresses addresses)
    {
        _context = context;
        _addresses = addresses;
    }

    /// <summary>Finds the recipient of a client message.</summary>
    /// <param name="row">The client row.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The recipient, or none with the reason to skip the message.</returns>
    public async Task<(NotificationRecipient? Recipient, string SkipReason)> FindAsync(NotificationDelivery row, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.ClientId is not { } clientId || row.AddressKind is not { } kind)
        {
            return (null, NoAddress);
        }

        var consent = await _context.ClientNotificationConsents
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ClientId == clientId && c.AddressKind == kind && c.IsGranted, ct);
        if (consent is null)
        {
            return (null, NoConsent);
        }

        var address = await _addresses.ReadAsync(clientId, kind, ct);
        if (address is null)
        {
            return (null, NoAddress);
        }

        // Checked before anything is sent and independent of when the change is handled: agreement to be messaged at one
        // phone number or mailbox is not agreement for the next one.
        if (!consent.Covers(_addresses.Fingerprint(kind, address)))
        {
            return (null, AddressChanged);
        }

        var recipientKind = kind == NotificationAddressKind.Phone ? NotificationRecipientKind.Phone : NotificationRecipientKind.Email;
        var valid = recipientKind == NotificationRecipientKind.Phone
            ? NotificationRecipient.IsE164(address)
            : NotificationRecipient.IsEmail(address);
        return valid ? (NotificationRecipient.Create(recipientKind, address), string.Empty) : (null, NoAddress);
    }
}
