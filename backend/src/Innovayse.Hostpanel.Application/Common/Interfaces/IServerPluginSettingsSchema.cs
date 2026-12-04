using Innovayse.Hostpanel.Application.Admin.Servers.Common;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>The per-server fields the plugin that serves a server module declares, read from its manifest.</summary>
public interface IServerPluginSettingsSchema
{
    /// <summary>Lists the per-server fields of a module, with their texts in the caller's language.</summary>
    /// <param name="module">The server's module.</param>
    /// <returns>The fields in declared order; empty when no installed plugin serves the module or it declares none.</returns>
    public IReadOnlyList<ServerPluginSettingField> For(string module);
}
