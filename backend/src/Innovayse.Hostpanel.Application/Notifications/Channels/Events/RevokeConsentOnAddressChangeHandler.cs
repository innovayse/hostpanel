using Innovayse.Hostpanel.Application.Audit.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Clients.Events;
using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Events;

/// <summary>
/// Withdraws a client's consent for a kind of address when that address changes: agreement to be messaged at one phone
/// number or mailbox is not agreement for the next one, so a new address is never messaged until the client opts in
/// again. The withdrawal is stamped with the moment it was handled and marked as caused by the change, so the portal can
/// say why the switch is off. Sending does not wait for this: the dispatcher already refuses an address the consent was not
/// given for. This keeps the stored answer, which the portal shows, in step. The events arrive through Wolverine's durable
/// outbox at least once and possibly late; a consent that covers the client's current address (a second handling, or an
/// opt-in given for the new address before the event arrived) is left alone.
/// </summary>
public sealed class RevokeConsentOnAddressChangeHandler
{
    /// <summary>The data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Reads the fingerprint of the client's current address.</summary>
    private readonly ClientNotificationAddresses _addresses;

    /// <summary>Records the withdrawal on the client's activity log.</summary>
    private readonly IActivityLogger _activity;

    /// <summary>The clock.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes a new instance of the <see cref="RevokeConsentOnAddressChangeHandler"/> class.</summary>
    /// <param name="context">The data context.</param>
    /// <param name="addresses">Reads the fingerprint of the client's current address.</param>
    /// <param name="activity">Records the withdrawal on the client's activity log.</param>
    /// <param name="clock">The clock.</param>
    public RevokeConsentOnAddressChangeHandler(
        IHostpanelDbContext context, ClientNotificationAddresses addresses, IActivityLogger activity, IClock clock)
    {
        _context = context;
        _addresses = addresses;
        _activity = activity;
        _clock = clock;
    }

    /// <summary>The client's phone number changed.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the consent is withdrawn.</returns>
    public Task HandleAsync(ClientPhoneChangedEvent evt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(evt);
        return RevokeAsync(evt.ClientId, NotificationAddressKind.Phone, ct);
    }

    /// <summary>The client's sign-in e-mail address changed.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the consent is withdrawn.</returns>
    public Task HandleAsync(ClientEmailChangedEvent evt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(evt);
        return RevokeAsync(evt.ClientId, NotificationAddressKind.Email, ct);
    }

    /// <summary>Withdraws the client's consent for one kind of address, when it is granted for another than the current one.</summary>
    /// <param name="clientId">The client.</param>
    /// <param name="kind">The kind of address that changed.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the change is saved.</returns>
    private async Task RevokeAsync(int clientId, NotificationAddressKind kind, CancellationToken ct)
    {
        var consent = await _context.ClientNotificationConsents
            .FirstOrDefaultAsync(c => c.ClientId == clientId && c.AddressKind == kind, ct);
        if (consent is null || !consent.IsGranted)
        {
            return;
        }

        var current = await _addresses.ReadFingerprintAsync(clientId, kind, ct);
        if (consent.Covers(current) || !consent.RevokeForAddressChange(_clock.UtcNow))
        {
            return;
        }

        await _activity.RecordAsync(
            new ActivityLogEntry(clientId, $"Notification channel messages by {kind} turned off: the address changed"), ct);
        await _context.SaveChangesAsync(ct);
    }
}
