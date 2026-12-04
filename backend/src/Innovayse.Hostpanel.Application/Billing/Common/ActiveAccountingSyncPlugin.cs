using Hostpanel.Sdk.Plugins.Accounting;

namespace Innovayse.Hostpanel.Application.Billing.Common;

/// <summary>An enabled accounting sync plugin, activated with its own settings, and the id its deliveries are recorded under.</summary>
/// <param name="PluginId">The plugin id from its manifest; what an accounting event record names as the plugin to tell.</param>
/// <param name="Plugin">The activated plugin, ready to be called.</param>
public sealed record ActiveAccountingSyncPlugin(string PluginId, IAccountingSyncPlugin Plugin);
