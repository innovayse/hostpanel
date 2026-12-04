namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Tells whether a product may provision its services as reseller accounts: whether the panel behind its server group has a plugin that
/// declares reseller support. The one check behind both the product commands that store the setting and nothing else, so a product never
/// holds a setting its panel cannot honour.
/// </summary>
public interface IProductResellerSupport
{
    /// <summary>Tells whether every server of the group is on a panel whose plugin declares reseller support.</summary>
    /// <param name="serverGroupId">The product's server group, or <see langword="null"/> for a product with none.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// <see langword="true"/> when the group holds at least one server and the plugin that serves each server's module declares the
    /// capability; <see langword="false"/> for no group, an empty group, or any server on a module no capable plugin serves.
    /// </returns>
    public Task<bool> SupportsAsync(int? serverGroupId, CancellationToken ct);
}
