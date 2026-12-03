using Innovayse.Hostpanel.Domain.Notifications.Enums;

namespace Innovayse.Hostpanel.Application.Notifications.Channels;

/// <summary>The caller's answer for one kind of address the notification channels may reach them at.</summary>
/// <param name="AddressKind">The kind of address.</param>
/// <param name="Offered">Whether a channel currently reaches clients this way; the portal shows only offered kinds.</param>
/// <param name="HasAddress">Whether the profile holds a usable address of the kind (a phone in international form, say).</param>
/// <param name="Granted">Whether the caller agrees to be reached there.</param>
/// <param name="GrantedAt">When they last opted in (UTC), or <see langword="null"/>.</param>
/// <param name="RevokedAt">When they last opted out (UTC), or <see langword="null"/>.</param>
/// <param name="AddressChangedAt">
/// When the consent was withdrawn because the address changed (UTC), or <see langword="null"/> when the current answer
/// is the caller's own; the portal tells them to opt in again for the new address.
/// </param>
public sealed record MyNotificationConsentDto(
    NotificationAddressKind AddressKind,
    bool Offered,
    bool HasAddress,
    bool Granted,
    DateTimeOffset? GrantedAt,
    DateTimeOffset? RevokedAt,
    DateTimeOffset? AddressChangedAt);
