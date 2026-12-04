namespace Innovayse.Hostpanel.Domain.Notifications.Enums;

/// <summary>Where one <see cref="NotificationDelivery"/> stands. Stored by name.</summary>
public enum NotificationDeliveryStatus
{
    /// <summary>Waiting for its next attempt, due at <see cref="NotificationDelivery.NextAttemptAt"/>.</summary>
    Pending = 0,

    /// <summary>Claimed by a dispatcher until <see cref="NotificationDelivery.NextAttemptAt"/>.</summary>
    Processing = 1,

    /// <summary>The channel accepted the message. Final.</summary>
    Delivered = 2,

    /// <summary>The channel deliberately sent nothing (an audience or kind it does not serve). Final.</summary>
    Skipped = 3,

    /// <summary>The channel refused the message for good, or every attempt failed. Final.</summary>
    Failed = 4,
}
