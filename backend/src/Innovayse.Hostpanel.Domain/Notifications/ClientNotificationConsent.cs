using Innovayse.Hostpanel.Domain.Notifications.Enums;
using Innovayse.Hostpanel.SharedKernel.Domain;
using Innovayse.Hostpanel.SharedKernel.Domain.Interfaces;

namespace Innovayse.Hostpanel.Domain.Notifications;

/// <summary>
/// Whether one client agreed to be reached by the notification channels at one kind of their own addresses (for example
/// text messages to their phone), and when they last said so. One row per client and address kind, in the
/// <c>ClientNotificationConsents</c> table. No row means no consent: a client is never messaged by a channel until they
/// opt in, and an opt-out takes effect for every message not yet sent, because the dispatcher asks again before each one.
/// A granted consent covers only the address it was given for: it keeps that address's keyed fingerprint, and the
/// dispatcher messages the client only while the fingerprint of their current address is the same one, so a changed
/// address is never messaged on the old consent, however late the change is noticed.
/// </summary>
public sealed class ClientNotificationConsent : BaseEntity, IAggregateRoot
{
    /// <summary>EF Core parameterless constructor: do not call directly.</summary>
    private ClientNotificationConsent() { }

    /// <summary>Gets the client the consent belongs to.</summary>
    public int ClientId { get; private set; }

    /// <summary>Gets the kind of address the consent is about.</summary>
    public NotificationAddressKind AddressKind { get; private set; }

    /// <summary>Gets whether the client currently agrees.</summary>
    public bool IsGranted { get; private set; }

    /// <summary>Gets when the client last opted in (UTC), or <see langword="null"/> when they never did.</summary>
    public DateTimeOffset? GrantedAt { get; private set; }

    /// <summary>Gets when the client last opted out (UTC), or <see langword="null"/> when they never did.</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>
    /// Gets when the consent was withdrawn because the address it was given for changed (UTC), or <see langword="null"/>
    /// when the current answer is the client's own. Cleared by the next opt-in, which is consent for the new address.
    /// </summary>
    public DateTimeOffset? AddressChangedAt { get; private set; }

    /// <summary>
    /// Gets the keyed fingerprint of the address the current agreement was given for, or <see langword="null"/> when the
    /// client does not agree. A granted consent always has one: agreeing needs an address to agree for.
    /// </summary>
    public string? AddressFingerprint { get; private set; }

    /// <summary>Records a client's first answer for one address kind.</summary>
    /// <param name="clientId">The client.</param>
    /// <param name="addressKind">The kind of address.</param>
    /// <param name="granted">Whether they agree.</param>
    /// <param name="now">When they answered (UTC).</param>
    /// <param name="addressFingerprint">
    /// The fingerprint of the client's address of the kind at the moment they answered; required to agree, ignored for a
    /// refusal.
    /// </param>
    /// <returns>A new, unsaved consent.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The client id is not positive or the kind is not defined.</exception>
    /// <exception cref="ArgumentException">The client agrees without an address fingerprint.</exception>
    public static ClientNotificationConsent Create(
        int clientId, NotificationAddressKind addressKind, bool granted, DateTimeOffset now, string? addressFingerprint)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(clientId);
        if (!Enum.IsDefined(addressKind))
        {
            throw new ArgumentOutOfRangeException(nameof(addressKind), "The address kind is not a defined value.");
        }

        var consent = new ClientNotificationConsent { ClientId = clientId, AddressKind = addressKind };
        consent.Set(granted, now, addressFingerprint);
        return consent;
    }

    /// <summary>
    /// Records a new answer. Repeating the current answer changes nothing, so its timestamp stays the moment it was given;
    /// agreeing again for a different address than the one covered is a new agreement, for that address.
    /// </summary>
    /// <param name="granted">Whether the client agrees.</param>
    /// <param name="now">When they answered (UTC).</param>
    /// <param name="addressFingerprint">
    /// The fingerprint of the client's address of the kind at the moment they answered; required to agree, ignored for a
    /// refusal.
    /// </param>
    /// <returns><see langword="true"/> when the answer changed.</returns>
    /// <exception cref="ArgumentException">The client agrees without an address fingerprint.</exception>
    public bool Set(bool granted, DateTimeOffset now, string? addressFingerprint)
    {
        if (granted && string.IsNullOrWhiteSpace(addressFingerprint))
        {
            throw new ArgumentException(
                "Agreeing needs the fingerprint of the address agreed for; a client without an address cannot opt in.",
                nameof(addressFingerprint));
        }

        var fingerprint = granted ? addressFingerprint : null;
        if (granted == IsGranted
            && string.Equals(fingerprint, AddressFingerprint, StringComparison.Ordinal)
            && (GrantedAt is not null || RevokedAt is not null))
        {
            return false;
        }

        IsGranted = granted;
        AddressFingerprint = fingerprint;
        AddressChangedAt = null;
        if (granted)
        {
            GrantedAt = now.ToUniversalTime();
        }
        else
        {
            RevokedAt = now.ToUniversalTime();
        }

        return true;
    }

    /// <summary>
    /// Withdraws the consent because the address it was given for changed: agreement to be messaged at one phone number
    /// or mailbox is not agreement for the next one. Nothing happens when the client has not agreed.
    /// </summary>
    /// <param name="now">When the address changed (UTC).</param>
    /// <returns><see langword="true"/> when a granted consent was withdrawn.</returns>
    public bool RevokeForAddressChange(DateTimeOffset now)
    {
        if (!IsGranted)
        {
            return false;
        }

        IsGranted = false;
        AddressFingerprint = null;
        RevokedAt = now.ToUniversalTime();
        AddressChangedAt = RevokedAt;
        return true;
    }

    /// <summary>
    /// Whether the client agrees to be messaged at the address with this fingerprint: they agree, and the agreement was
    /// given for this very address.
    /// </summary>
    /// <param name="addressFingerprint">
    /// The fingerprint of the client's current address of the kind, or <see langword="null"/> when they have none.
    /// </param>
    /// <returns><see langword="true"/> when the address may be messaged.</returns>
    public bool Covers(string? addressFingerprint) =>
        IsGranted
        && AddressFingerprint is not null
        && string.Equals(AddressFingerprint, addressFingerprint, StringComparison.Ordinal);
}
