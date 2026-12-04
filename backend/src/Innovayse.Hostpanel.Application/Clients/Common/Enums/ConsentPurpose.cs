namespace Innovayse.Hostpanel.Application.Clients.Common.Enums;

/// <summary>What a consent recorded on a client account is for.</summary>
public enum ConsentPurpose
{
    /// <summary>Marketing emails.</summary>
    Marketing = 0,

    /// <summary>Notification channel messages to the client's phone number (text messages and similar).</summary>
    NotificationChannelsPhone = 1,

    /// <summary>Notification channel messages to the client's sign-in e-mail address.</summary>
    NotificationChannelsEmail = 2,
}
