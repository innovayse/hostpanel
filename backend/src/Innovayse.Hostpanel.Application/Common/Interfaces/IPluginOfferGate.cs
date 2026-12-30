namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Tells whether the plugin that owns an offer can stand behind a sale of it now. The one rule every way of buying an
/// offer is held to: a sale nobody would be told about is not taken.
/// </summary>
public interface IPluginOfferGate
{
    /// <summary>
    /// Says whether the plugin fulfils and is loaded, switched on, configured and migrated, without building it.
    /// </summary>
    /// <param name="pluginId">The offer's owner.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when its offers may be sold now.</returns>
    public Task<bool> IsSellingAsync(string pluginId, CancellationToken ct);

    /// <summary>Says whether the plugin is loaded and takes no fulfilment at all, so nothing is ever delivered to it.</summary>
    /// <param name="pluginId">The offer's owner.</param>
    /// <returns>
    /// <see langword="true"/> for a loaded plugin with no fulfilment; <see langword="false"/> for a fulfilling one and for one
    /// that is not loaded, which may fulfil once it is back.
    /// </returns>
    public bool NeverFulfils(string pluginId);

    /// <summary>Says whether a plugin with this id is loaded, whether or not it is switched on or configured.</summary>
    /// <param name="pluginId">The offer's owner.</param>
    /// <returns><see langword="true"/> when the plugin is installed, so an admin can still bring it back.</returns>
    public bool IsInstalled(string pluginId);
}
