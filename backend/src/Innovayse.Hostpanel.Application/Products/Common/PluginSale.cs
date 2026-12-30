namespace Innovayse.Hostpanel.Application.Products.Common;

/// <summary>The plugin that owns a product it sells once through the plugin sales API, and its own name of that offer.</summary>
/// <param name="PluginId">The owning plugin's id.</param>
/// <param name="OfferKey">The plugin's name of the offer, unique within the plugin.</param>
public sealed record PluginSale(string PluginId, string OfferKey);
