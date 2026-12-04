namespace Innovayse.Hostpanel.Application.Admin.Servers.Queries.GetServerPluginSettings;

/// <summary>Reads the per-server plugin fields the server form shows for a module, with what a server has saved for them.</summary>
/// <param name="Module">The module chosen on the form.</param>
/// <param name="ServerId">The server being edited, or <see langword="null"/> for a new one.</param>
public sealed record GetServerPluginSettingsQuery(string Module, int? ServerId);
