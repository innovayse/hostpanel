namespace Innovayse.Hostpanel.Application.Admin.Servers.Common;

/// <summary>One choice of a <see cref="Enums.ServerPluginSettingKind.Select"/> per-server plugin setting.</summary>
/// <param name="Value">The value stored when it is chosen.</param>
/// <param name="Label">What the form shows, in the caller's language.</param>
public sealed record ServerPluginSettingOptionDto(string Value, string Label);
