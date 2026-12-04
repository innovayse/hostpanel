using System.Globalization;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Domain.Servers;

namespace Innovayse.Hostpanel.Application.Admin.Servers.Common;

/// <summary>
/// Checks an operator's save of a server's per-server plugin settings against the fields the plugin declares, and turns
/// the saved values into what the admin form may read. The one place both rules live, so the save and the read agree.
/// </summary>
public static class ServerPluginSettingsRules
{
    /// <summary>The longest value of one setting, in characters.</summary>
    public const int MaxValueLength = 1000;

    /// <summary>
    /// Checks a save: every key is declared, every filled value fits its field, no key is cleared that is not declared,
    /// every required field has a value once the save is applied, and the stored form of the result is not longer than the
    /// domain allows.
    /// </summary>
    /// <param name="fields">The fields the plugin declares for the server's module.</param>
    /// <param name="stored">The values saved before this save.</param>
    /// <param name="changes">The values the form sent, or <see langword="null"/> for none; a blank value keeps the stored one.</param>
    /// <param name="clears">The keys the operator cleared, or <see langword="null"/> for none.</param>
    /// <returns><see langword="true"/> when the save may be applied.</returns>
    public static bool IsValid(
        IReadOnlyList<ServerPluginSettingField> fields,
        ServerPluginSettings stored,
        IReadOnlyDictionary<string, string>? changes,
        IReadOnlyCollection<string>? clears)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(stored);

        var byKey = fields.ToDictionary(field => field.Key, StringComparer.Ordinal);
        foreach (var key in clears ?? [])
        {
            if (!byKey.ContainsKey(key))
            {
                return false;
            }
        }

        foreach (var (key, value) in changes ?? new Dictionary<string, string>())
        {
            if (!byKey.TryGetValue(key, out var field))
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(value) && !Fits(field, value.Trim()))
            {
                return false;
            }
        }

        var after = stored.TryApply(changes, clears);
        return after is not null && fields.Where(field => field.Required).All(field => after.Values.ContainsKey(field.Key));
    }

    /// <summary>Builds what the admin form reads for each declared field: a plain value as saved, a secret only as "is set".</summary>
    /// <param name="fields">The fields the plugin declares for the server's module.</param>
    /// <param name="stored">The values saved for the server; empty for a server not yet created.</param>
    /// <returns>One entry per field, in declared order.</returns>
    public static IReadOnlyList<ServerPluginSettingDto> ForForm(IReadOnlyList<ServerPluginSettingField> fields, ServerPluginSettings stored)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(stored);

        return fields
            .Select(field =>
            {
                var hasValue = stored.Values.TryGetValue(field.Key, out var value);
                return new ServerPluginSettingDto(field, field.Kind is ServerPluginSettingKind.Secret ? null : value, hasValue);
            })
            .ToList();
    }

    /// <summary>Whether a filled value fits its field.</summary>
    /// <param name="field">The field.</param>
    /// <param name="value">The trimmed value.</param>
    /// <returns><see langword="true"/> when the value may be stored.</returns>
    private static bool Fits(ServerPluginSettingField field, string value)
    {
        if (value.Length > MaxValueLength
            || (field.Kind is not ServerPluginSettingKind.Textarea && value.Any(char.IsControl)))
        {
            return false;
        }

        return field.Kind switch
        {
            ServerPluginSettingKind.Number => decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
                && (field.Min is null || number >= field.Min)
                && (field.Max is null || number <= field.Max),
            ServerPluginSettingKind.Boolean => value is "true" or "false",
            ServerPluginSettingKind.Select => field.Options.Any(option => string.Equals(option.Value, value, StringComparison.Ordinal)),
            ServerPluginSettingKind.Url => Uri.TryCreate(value, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                && uri.UserInfo.Length == 0,
            _ => true,
        };
    }
}
