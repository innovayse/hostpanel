namespace Innovayse.Hostpanel.Domain.Notifications.Enums;

/// <summary>
/// Which of a client's own addresses a notification channel reaches them at. Stored by name. Values start at 1; 0 is not
/// a kind.
/// </summary>
public enum NotificationAddressKind
{
    /// <summary>The phone number on the client's profile (text messages and similar).</summary>
    Phone = 1,

    /// <summary>The client's sign-in e-mail address.</summary>
    Email = 2,
}
