using Hostpanel.Sdk.Plugins.SignIn;

namespace Innovayse.Hostpanel.Application.Auth.Common;

/// <summary>A usable sign-in plugin, built and checked by <c>ISignInPluginResolver</c>.</summary>
/// <param name="PluginId">The plugin id from its manifest.</param>
/// <param name="ProviderKey">The plugin's provider key, already checked against the SDK's shape.</param>
/// <param name="DisplayName">The plugin's name, shown on the sign-in button.</param>
/// <param name="HasIcon">Whether the plugin ships an icon.</param>
/// <param name="Plugin">The plugin instance.</param>
public sealed record ActiveSignInPlugin(
    string PluginId, string ProviderKey, string DisplayName, bool HasIcon, ISignInPlugin Plugin);
