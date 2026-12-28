using System.Text.Json;

namespace Innovayse.Hostpanel.Application.Plugins.Common;

/// <summary>One plugin page with its view document, every label in the caller's language.</summary>
/// <param name="PluginId">The plugin id.</param>
/// <param name="Id">The page id.</param>
/// <param name="Path">The page path below the plugin's own prefix in the panel.</param>
/// <param name="Title">The title, in the caller's language.</param>
/// <param name="View">The view document (<c>Hostpanel.Sdk.Plugins.Ui.PluginViews</c>), its labels resolved.</param>
/// <param name="ExternalOrigins">
/// The web origins (scheme, host and port, such as <c>https://example.com</c>) the view's absolute links may point at:
/// the manifest's <c>externalOrigins</c>, as written there, then the <c>https</c> origins of the caller's own bound
/// services (<see cref="PluginFrameOriginResolver.LinkOrigins"/>); empty when there are none. The panels need them to
/// render the view's link blocks, which may point at an absolute <c>https</c> address only on one of these origins.
/// </param>
/// <param name="Layout">The layout the panel renders the page in, a <c>PluginPageLayouts</c> value, never absent.</param>
/// <param name="FrameOrigins">
/// The origins a <c>preview</c> block may frame for this caller (<see cref="PluginFrameOriginResolver"/>), also what the
/// client's document policy narrows <c>frame-src</c> to; empty in the admin panel.
/// </param>
/// <param name="IconVersion">The plugin's version when it ships an icon the icon routes serve, the cache key of its address; <see langword="null"/> when it ships none.</param>
public sealed record PluginPageViewDto(
    string PluginId,
    string Id,
    string Path,
    string Title,
    JsonElement View,
    IReadOnlyList<string> ExternalOrigins,
    string Layout,
    IReadOnlyList<string> FrameOrigins,
    string? IconVersion);
