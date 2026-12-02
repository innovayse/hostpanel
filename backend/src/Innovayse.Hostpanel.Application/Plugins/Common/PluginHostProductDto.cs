namespace Innovayse.Hostpanel.Application.Plugins.Common;

/// <summary>The columns of one product the plugin host API shares; nothing else of the row leaves the query.</summary>
/// <param name="Id">Product primary key.</param>
/// <param name="Name">The product's display name.</param>
public sealed record PluginHostProductDto(int Id, string Name);
