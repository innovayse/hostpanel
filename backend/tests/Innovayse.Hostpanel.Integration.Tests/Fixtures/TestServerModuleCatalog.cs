using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Infrastructure.Plugins;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// The module catalog of the shared test host: the real catalog plus <see cref="TestPanelModules.Supported"/>, listed as plugin
/// modules, so a server created through the admin routes may name the panels the provisioning test doubles stand in for, as it
/// would name the modules of an installed panel plugin.
/// </summary>
internal sealed class TestServerModuleCatalog : IServerModuleCatalog
{
    /// <summary>The display name the test modules are listed under, as a plugin's name would be.</summary>
    private const string TestPluginName = "Test panel plugin";

    /// <summary>The real catalog, read for the host's own modules and those of any loaded plugin.</summary>
    private readonly IServerModuleCatalog _inner;

    /// <summary>Initializes a new instance of the <see cref="TestServerModuleCatalog"/> class.</summary>
    /// <param name="registry">The loaded plugins, which the real catalog reads for the host's own modules and theirs.</param>
    public TestServerModuleCatalog(PluginRegistry registry)
    {
        _inner = new ServerModuleCatalog(registry);
    }

    /// <inheritdoc/>
    public IReadOnlyList<ServerModuleOptionDto> List()
    {
        var options = _inner.List().ToList();
        foreach (var id in TestPanelModules.Supported.Where(id => !options.Any(option => ServerModules.Same(option.Id, id))))
        {
            options.Add(new ServerModuleOptionDto(id, TestPluginName, ServerModuleSource.Plugin));
        }

        return options;
    }

    /// <inheritdoc/>
    public string? Canonical(string module, string? stored = null)
    {
        return _inner.Canonical(module, stored) ?? TestPanelModules.Supported.FirstOrDefault(id => ServerModules.Same(id, module));
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> ModulesOf(string pluginId)
    {
        return _inner.ModulesOf(pluginId);
    }
}
