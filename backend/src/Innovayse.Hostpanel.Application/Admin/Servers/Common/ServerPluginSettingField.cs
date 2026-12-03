using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;

namespace Innovayse.Hostpanel.Application.Admin.Servers.Common;

/// <summary>
/// One per-server field a server's plugin declares, as the host reads it from the plugin's manifest: what the server form
/// shows and what a saved value must be. The texts are already in the caller's language.
/// </summary>
/// <param name="Key">The key the value is stored and handed to the plugin under.</param>
/// <param name="Label">The field's label.</param>
/// <param name="Description">The help text under the field, or <see langword="null"/>.</param>
/// <param name="Placeholder">The placeholder, or <see langword="null"/>.</param>
/// <param name="Kind">The input the field takes.</param>
/// <param name="Required">Whether a server of the module must have a value.</param>
/// <param name="Min">The lowest number allowed, for a number field, or <see langword="null"/>.</param>
/// <param name="Max">The highest number allowed, for a number field, or <see langword="null"/>.</param>
/// <param name="Options">The choices of a select field; empty otherwise.</param>
public sealed record ServerPluginSettingField(
    string Key,
    string Label,
    string? Description,
    string? Placeholder,
    ServerPluginSettingKind Kind,
    bool Required,
    decimal? Min,
    decimal? Max,
    IReadOnlyList<ServerPluginSettingOptionDto> Options);
