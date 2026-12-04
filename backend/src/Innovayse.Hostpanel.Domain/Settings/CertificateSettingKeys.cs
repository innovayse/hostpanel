using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Domain.Settings;

/// <summary>
/// The operator settings of the certificates the host sells through certificate plugins. Not public. Seeded by
/// <c>PortalSettingsSeeder</c>, edited on the System Settings page, validated by <c>UpdateSettingHandler</c>.
/// </summary>
public static class CertificateSettingKeys
{
    /// <summary>
    /// Whether terminating a certificate service also revokes its issued certificate: <c>true</c>, <c>false</c>, or empty to
    /// follow the deployment's <c>Certificates:RevokeOnTermination</c> configuration (off unless configured). An order that is
    /// not issued yet is always cancelled whatever this says. Every change is audited: a revocation cannot be undone.
    /// </summary>
    public const string RevokeOnTermination = "certificates.revoke_on_termination";

    /// <summary>The shape each key accepts, with its canonical spelling.</summary>
    public static readonly IReadOnlyDictionary<string, ValuePattern> Patterns =
        new Dictionary<string, ValuePattern>
        {
            [RevokeOnTermination] = new(
                new Regex("^(true|false)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                "true or false, or empty for the server's configured default",
                v => v.ToLowerInvariant()),
        };

    /// <summary>Every key with its seeded value and the description shown in System Settings.</summary>
    public static readonly IReadOnlyList<SettingDefault> Defaults =
    [
        new(RevokeOnTermination, string.Empty, "Revoke the issued certificate when a certificate service is terminated (true/false). Empty follows the server configuration, which is off unless set. An order not issued yet is always cancelled."),
    ];

    /// <summary>Whether a change of <paramref name="key"/> is written to the activity log.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns><see langword="true"/> for <see cref="RevokeOnTermination"/>, whose effect cannot be undone.</returns>
    public static bool IsAudited(string key) => string.Equals(key, RevokeOnTermination, StringComparison.Ordinal);

    /// <summary>Whether <paramref name="key"/> is a certificate key that may be saved empty.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns><see langword="true"/> for <see cref="RevokeOnTermination"/>, whose empty value follows the configuration.</returns>
    public static bool AllowsEmpty(string key) => string.Equals(key, RevokeOnTermination, StringComparison.Ordinal);

    /// <summary>Reads the stored value of <see cref="RevokeOnTermination"/>.</summary>
    /// <param name="value">The stored value, or <see langword="null"/> when the row does not exist.</param>
    /// <param name="configured">The deployment's configured default.</param>
    /// <returns>The stored choice, or <paramref name="configured"/> for a missing, empty or unknown value.</returns>
    public static bool ReadRevokeOnTermination(string? value, bool configured) =>
        bool.TryParse(value?.Trim(), out var stored) ? stored : configured;
}
