using System.Net.Mail;
using Innovayse.Hostpanel.Application.Common.Settings;

namespace Innovayse.Hostpanel.Application.Notifications.Common;

/// <summary>Startup rules for the mailboxes the platform sends its own mail to, so a typo fails at boot and not on the first lost mail.</summary>
public static class NotificationAddressRules
{
    /// <summary>The refusal shown when the rules fail; names the settings and what an address must be.</summary>
    public const string FailureMessage =
        "Notifications:ContactEmail and Notifications:AdminEmail must each be empty (feature not in use) or a valid email address "
        + "of a real mailbox or alias, such as support@yourdomain.com (set Notifications__ContactEmail / Notifications__AdminEmail, "
        + "EMAIL_TO in this deployment's .env).";

    /// <summary>Checks the configured addresses.</summary>
    /// <param name="options">The bound notification options.</param>
    /// <returns><see langword="true"/> when each configured address is empty or a valid email.</returns>
    /// <remarks>
    /// An empty address stays allowed: a deployment that does not use the contact form or staff alerts leaves it unset, and the
    /// features that need it refuse by name where they are used. A set but malformed address is refused at boot.
    /// </remarks>
    public static bool IsValid(NotificationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        return IsEmptyOrEmail(options.ContactEmail) && IsEmptyOrEmail(options.AdminEmail);
    }

    /// <summary>Whether the value is one syntactically valid email address, without a display name.</summary>
    /// <param name="value">The configured address.</param>
    /// <returns><see langword="true"/> for a plain <c>local@domain.tld</c> address.</returns>
    public static bool IsEmail(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim() != value)
        {
            return false;
        }

        if (!MailAddress.TryCreate(value, out var parsed) || !string.Equals(parsed.Address, value, StringComparison.Ordinal))
        {
            return false;
        }

        return parsed.Host.Contains('.', StringComparison.Ordinal);
    }

    /// <summary>Whether the value is unset or a valid email.</summary>
    /// <param name="value">The configured address.</param>
    /// <returns><see langword="true"/> when blank or valid.</returns>
    private static bool IsEmptyOrEmail(string? value) => string.IsNullOrWhiteSpace(value) || IsEmail(value);
}
