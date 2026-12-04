using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Domain.Settings;

/// <summary>
/// The operator settings of external sign-in (sign-in plugins). Both are off by default and both weaken a security
/// control, so every change is written to the activity log. Seeded by <c>PortalSettingsSeeder</c> through
/// <see cref="GeneralSettingKeys"/>, edited on the admin settings page.
/// </summary>
public static class SignInSettingKeys
{
    /// <summary>
    /// Whether an external sign-in whose provider-verified email matches no account creates a new account (and its client).
    /// Off by default.
    /// </summary>
    public const string AllowRegistration = "auth.external_sign_in_registration";

    /// <summary>
    /// Whether an external sign-in whose provider-verified email matches an existing account links to it and signs in.
    /// Off by default: until then an identity only signs in once its owner linked it while signed in.
    /// </summary>
    public const string AllowEmailLink = "auth.external_sign_in_email_link";

    /// <summary>The stored value of a switch that is on.</summary>
    public const string On = "true";

    /// <summary>The stored value of a switch that is off.</summary>
    public const string Off = "false";

    /// <summary>The shape a switch accepts.</summary>
    private static readonly ValuePattern Switch = new(
        new Regex("^(true|false)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        "true or false",
        v => v.ToLowerInvariant());

    /// <summary>The shape each key accepts, with its canonical spelling.</summary>
    public static readonly IReadOnlyDictionary<string, ValuePattern> Patterns =
        new Dictionary<string, ValuePattern>
        {
            [AllowRegistration] = Switch,
            [AllowEmailLink] = Switch,
        };

    /// <summary>Every key with its seeded value and the description shown in System Settings.</summary>
    public static readonly IReadOnlyList<SettingDefault> Defaults =
    [
        new(AllowRegistration, Off, "Create a new account when someone signs in with an external provider that verified an email no account uses (true/false). Off by default."),
        new(AllowEmailLink, Off, "Link an external sign-in to the existing account whose email the provider verified, and sign in (true/false). Off by default."),
    ];

    /// <summary>Whether a change of <paramref name="key"/> is written to the activity log.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns><see langword="true"/> for both keys: each weakens a security control.</returns>
    public static bool IsAudited(string key) => Patterns.ContainsKey(key);

    /// <summary>Whether a stored value reads as an enabled switch.</summary>
    /// <param name="value">The stored value, or <see langword="null"/> when the row does not exist.</param>
    /// <returns><see langword="true"/> only for <c>true</c>, in any case; a missing or odd value is off.</returns>
    public static bool IsOn(string? value) => string.Equals(value, On, StringComparison.OrdinalIgnoreCase);
}
