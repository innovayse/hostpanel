using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Application.Products.Extensions;

/// <summary>The one question every way of selling asks about the offers among the products at hand.</summary>
public static class PluginOfferGateExtensions
{
    /// <summary>Reads which owners of offers cannot stand behind a sale now, asking once for each.</summary>
    /// <param name="gate">The gate.</param>
    /// <param name="owners">The owner of each product; <see langword="null"/> for a product that is no offer.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The owners whose offers may not be sold now; empty when no product is an offer.</returns>
    public static async Task<IReadOnlySet<string>> UnavailableOwnersAsync(
        this IPluginOfferGate gate, IEnumerable<string?> owners, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(gate);

        var unavailable = new HashSet<string>(StringComparer.Ordinal);
        foreach (var owner in owners.OfType<string>().Distinct(StringComparer.Ordinal).ToList())
        {
            if (!await gate.IsSellingAsync(owner, ct))
            {
                unavailable.Add(owner);
            }
        }

        return unavailable;
    }
}
