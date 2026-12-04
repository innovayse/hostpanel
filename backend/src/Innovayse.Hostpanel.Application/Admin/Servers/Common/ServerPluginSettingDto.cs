namespace Innovayse.Hostpanel.Application.Admin.Servers.Common;

/// <summary>One per-server plugin field of a server as the admin form reads it: the field and what is saved for it.</summary>
/// <param name="Field">The field the plugin declares.</param>
/// <param name="Value">
/// The saved value, or <see langword="null"/> when none is saved or the field is a secret: a stored secret never leaves the
/// server, and <paramref name="HasValue"/> tells the form that one is kept.
/// </param>
/// <param name="HasValue">Whether a value is saved.</param>
public sealed record ServerPluginSettingDto(ServerPluginSettingField Field, string? Value, bool HasValue);
