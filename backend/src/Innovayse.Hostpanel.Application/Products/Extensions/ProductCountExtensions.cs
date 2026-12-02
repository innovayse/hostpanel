using Innovayse.Hostpanel.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Products.Extensions;

/// <summary>Counts product rows, for the instance limit that other modules ask the Products module about.</summary>
public static class ProductCountExtensions
{
    /// <summary>Counts every product row, hidden ones included. There is no soft delete, so every row is a place taken.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How many products the installation holds.</returns>
    public static Task<int> CountProductsAsync(this IHostpanelDbContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Products.AsNoTracking().CountAsync(ct);
    }
}
