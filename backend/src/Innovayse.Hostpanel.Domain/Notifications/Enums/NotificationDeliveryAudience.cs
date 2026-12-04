namespace Innovayse.Hostpanel.Domain.Notifications.Enums;

/// <summary>Who one <see cref="NotificationDelivery"/> is for. Stored by name. Values start at 1; 0 is not an audience.</summary>
public enum NotificationDeliveryAudience
{
    /// <summary>The operator's staff; the channel sends it where its own settings say.</summary>
    Staff = 1,

    /// <summary>The client the event is about, at an address they agreed to be reached at.</summary>
    Client = 2,
}
