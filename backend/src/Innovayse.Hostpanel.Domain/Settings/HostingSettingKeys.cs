using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Domain.Settings;

/// <summary>
/// The operator settings of the hosting the host gives plugins. Not public. Seeded by <c>PortalSettingsSeeder</c>, edited on
/// the System Settings page, validated by <c>UpdateSettingHandler</c>.
/// </summary>
public static class HostingSettingKeys
{
    /// <summary>
    /// The shared zones: DNS zones the operator hands out one label of per service, with a wildcard record and certificate
    /// (<c>sites.example.net</c> for <c>*.sites.example.net</c>). A companion host of a service domain exactly one label under
    /// such a zone, such as a site's stage, is then the sibling <c>shop-stage.sites.example.net</c> instead of
    /// <c>stage.shop.sites.example.net</c>, which the wildcard would not cover. Zones are separated by new lines, commas or
    /// spaces; empty for none.
    /// </summary>
    public const string SharedZones = "hosting.shared_zones";

    /// <summary>The characters that separate the zones of <see cref="SharedZones"/>.</summary>
    private static readonly char[] Separators = [',', ' ', '\t', '\r', '\n'];

    /// <summary>The shape each key accepts, with its canonical spelling.</summary>
    public static readonly IReadOnlyDictionary<string, ValuePattern> Patterns =
        new Dictionary<string, ValuePattern>
        {
            [SharedZones] = new(
                new Regex(
                    @"^[\s,]*(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}\.?(?:[\s,]+(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}\.?)*[\s,]*\z",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                    TimeSpan.FromSeconds(1)),
                "domain names such as sites.example.net, one per line, or empty for none",
                v => string.Join('\n', ParseZones(v))),
        };

    /// <summary>Every key with its seeded value and the description shown in System Settings.</summary>
    public static readonly IReadOnlyList<SettingDefault> Defaults =
    [
        new(SharedZones, string.Empty, "Shared zones, one per line (sites.example.net): zones whose every service is one label with a wildcard DNS record and certificate. A site's stage under such a zone is named shop-stage.sites.example.net instead of stage.shop.sites.example.net. Empty for none."),
    ];

    /// <summary>Whether <paramref name="key"/> is a hosting key that may be saved empty.</summary>
    /// <param name="key">The setting key.</param>
    /// <returns><see langword="true"/> for <see cref="SharedZones"/>, whose empty value means no zone.</returns>
    public static bool AllowsEmpty(string key) => string.Equals(key, SharedZones, StringComparison.Ordinal);

    /// <summary>Reads the zones of a stored <see cref="SharedZones"/> value.</summary>
    /// <param name="value">The stored value, or <see langword="null"/> when the row does not exist.</param>
    /// <returns>The distinct zones, lower case, without a trailing dot; empty for none.</returns>
    public static IReadOnlyList<string> ParseZones(string? value)
    {
        return (value ?? string.Empty)
            .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(zone => zone.TrimEnd('.').ToLowerInvariant())
            .Where(zone => zone.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }
}
