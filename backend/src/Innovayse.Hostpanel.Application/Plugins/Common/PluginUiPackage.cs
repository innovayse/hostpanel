using Hostpanel.Sdk.Plugins.Manifest;

namespace Innovayse.Hostpanel.Application.Plugins.Common;

/// <summary>What a panel needs of one available plugin to show its pages: the manifest and the view documents.</summary>
/// <param name="Manifest">The manifest, validated at load.</param>
/// <param name="Views">The view documents its pages and slots name, validated at load.</param>
/// <param name="HasIcon">Whether the plugin ships an icon the icon routes serve.</param>
public sealed record PluginUiPackage(PluginManifest Manifest, PluginViewDocuments Views, bool HasIcon)
{
    /// <summary>
    /// The plugin's version when it ships an icon, <see langword="null"/> when it ships none. A screen puts it in the icon's
    /// address, which is cached, so an update shows the new icon at once.
    /// </summary>
    public string? IconVersion => HasIcon ? Manifest.Version : null;
}
