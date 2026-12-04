using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Plugins.Common;

namespace Innovayse.Hostpanel.Infrastructure.Plugins;

/// <summary>
/// Reads the per-server fields (<see cref="PluginManifest.ServerSettings"/>) of the installed plugin that serves a server
/// module. A panel plugin wins over a virtual server plugin, as it does for every provisioning call; a module two plugins
/// claim, or none, has no fields.
/// </summary>
public sealed class ServerPluginSettingsSchema : IServerPluginSettingsSchema
{
    /// <summary>Finds the installed plugin that serves a server module.</summary>
    private readonly IServerModulePluginResolver _resolver;

    /// <summary>The loaded plugins, whose manifests declare the fields.</summary>
    private readonly PluginRegistry _registry;

    /// <summary>Initializes a new instance of the <see cref="ServerPluginSettingsSchema"/> class.</summary>
    /// <param name="resolver">Finds the installed plugin that serves a server module.</param>
    /// <param name="registry">The loaded plugins.</param>
    public ServerPluginSettingsSchema(IServerModulePluginResolver resolver, PluginRegistry registry)
    {
        _resolver = resolver;
        _registry = registry;
    }

    /// <inheritdoc/>
    public IReadOnlyList<ServerPluginSettingField> For(string module)
    {
        ArgumentNullException.ThrowIfNull(module);

        var manifest = ServingManifest(module, PluginCapabilities.ProvisioningPanel)
            ?? ServingManifest(module, PluginCapabilities.VirtualServer);
        if (manifest is null)
        {
            return [];
        }

        return manifest.ServerSettings
            .Select(setting => new ServerPluginSettingField(
                setting.Key,
                PluginText.Resolve(manifest, setting.Label),
                PluginText.Resolve(manifest, setting.Description),
                PluginText.Resolve(manifest, setting.Placeholder),
                (ServerPluginSettingKind)(int)setting.Type,
                setting.Required,
                setting.Min,
                setting.Max,
                setting.Options.Select(option => new ServerPluginSettingOptionDto(option.Value, PluginText.Resolve(manifest, option.Label))).ToList()))
            .ToList();
    }

    /// <summary>Finds the manifest of the one plugin that serves the module with a capability.</summary>
    /// <param name="module">The server module.</param>
    /// <param name="capability">The capability.</param>
    /// <returns>The manifest, or <see langword="null"/> when no single plugin serves it.</returns>
    private PluginManifest? ServingManifest(string module, string capability)
    {
        var match = _resolver.Find(module, capability);
        return match.Outcome is ServerModulePluginOutcome.Served && match.PluginId is not null
            ? _registry.Find(match.PluginId)?.Manifest
            : null;
    }
}
