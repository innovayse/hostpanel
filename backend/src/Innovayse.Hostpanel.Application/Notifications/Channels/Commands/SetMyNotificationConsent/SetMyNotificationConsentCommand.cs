using Innovayse.Hostpanel.Domain.Notifications.Enums;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.SetMyNotificationConsent;

/// <summary>
/// The caller agrees, or no longer agrees, to be reached by the notification channels at one kind of their own addresses.
/// The client is resolved by the handler, never taken from the body.
/// </summary>
/// <param name="AddressKind">The kind of address.</param>
/// <param name="Granted">Whether the caller agrees.</param>
public sealed record SetMyNotificationConsentCommand(NotificationAddressKind AddressKind, bool Granted);
