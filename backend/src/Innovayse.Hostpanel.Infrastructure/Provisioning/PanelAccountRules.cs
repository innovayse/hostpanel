using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>
/// The account name rules the host applies where staff enter an account username or primary domain, asked of the panel
/// plugin that serves the server's module when it declares <see cref="PluginCapabilities.ProvisioningPanelAccountRules"/>.
/// The host keeps no panel rule of its own.
/// </summary>
/// <remarks>
/// A module no plugin serves, a plugin without the capability, and a plugin that is off or fails to answer all accept the
/// name: the check is an early warning, and the provisioning call stays the authority that refuses with
/// <c>PANEL_USERNAME_INVALID</c> or <c>PANEL_DOMAIN_INVALID</c>. Blocking a save because a plugin is briefly unavailable
/// would stop staff from recording an account that is fine.
/// </remarks>
public sealed class PanelAccountRules : IPanelAccountRules
{
    /// <summary>Finds the installed plugin that serves a server module.</summary>
    private readonly IServerModulePluginResolver _resolver;

    /// <summary>Activates the panel plugin and runs its check.</summary>
    private readonly PanelPluginCaller _caller;

    /// <summary>Structured logger; it never receives a name.</summary>
    private readonly ILogger<PanelAccountRules> _logger;

    /// <summary>Initializes a new instance of the <see cref="PanelAccountRules"/> class.</summary>
    /// <param name="resolver">Finds the installed plugin that serves a server module.</param>
    /// <param name="caller">Activates the panel plugin and runs its check.</param>
    /// <param name="logger">Structured logger.</param>
    public PanelAccountRules(IServerModulePluginResolver resolver, PanelPluginCaller caller, ILogger<PanelAccountRules> logger)
    {
        _resolver = resolver;
        _caller = caller;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<string?> RefusalAsync(PanelAccountNamesToCheck names, CancellationToken ct)
    {
        var user = string.IsNullOrWhiteSpace(names.Username) ? null : names.Username;
        var primaryDomain = string.IsNullOrWhiteSpace(names.Domain) ? null : names.Domain;
        if (user is null && primaryDomain is null)
        {
            return null;
        }

        var panel = _resolver.Find(names.Module, PluginCapabilities.ProvisioningPanel);
        if (panel.Outcome is not ServerModulePluginOutcome.Served
            || !_caller.Declares(panel.PluginId!, PluginCapabilities.ProvisioningPanelAccountRules))
        {
            return null;
        }

        var context = new PanelAccountNamesContext(
            user, primaryDomain, names.IsNewAccount ? PanelAccountNameUse.NewAccount : PanelAccountNameUse.ExistingAccount);
        PanelAccountNamesCheck check;
        try
        {
            check = await _caller.RunAsync<IProvisioningPanelAccountRulesPlugin, PanelAccountNamesCheck>(
                panel.PluginId!,
                nameof(IProvisioningPanelAccountRulesPlugin.CheckAccountNamesAsync),
                (plugin, token) => plugin.CheckAccountNamesAsync(context, token),
                ct);
        }
        catch (Exception ex) when (ex is PanelPluginCallException
            || (ex is DomainRuleException rule && rule.Code is HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE))
        {
            // The caller logged the plugin and the failure; the provisioning call still applies the panel's rules.
            _logger.LogInformation("The account name rules of module {Module} could not be asked, so the names are accepted.", names.Module);
            return null;
        }

        if (check is null)
        {
            return null;
        }

        if (!check.UsernameAccepted)
        {
            return HostpanelErrorCodes.PANEL_USERNAME_INVALID;
        }

        return check.DomainAccepted ? null : HostpanelErrorCodes.PANEL_DOMAIN_INVALID;
    }
}
