namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.RetryNotificationDelivery;

/// <summary>Puts one failed notification delivery back in the queue, at staff's request.</summary>
/// <param name="DeliveryId">The delivery id.</param>
public sealed record RetryNotificationDeliveryCommand(int DeliveryId);
