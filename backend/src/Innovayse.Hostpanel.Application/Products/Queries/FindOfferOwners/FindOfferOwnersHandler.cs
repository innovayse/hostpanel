using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Products.Queries.FindOfferOwners;

/// <summary>Handles <see cref="FindOfferOwnersQuery"/>: reads who owns the offers among the products.</summary>
public sealed class FindOfferOwnersHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    public FindOfferOwnersHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The products asked about.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Each owning plugin once; empty when none of the products is a plugin's offer. Never refuses.</returns>
    public async Task<Result<IReadOnlyList<string>>> HandleAsync(FindOfferOwnersQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.ProductIds.Count == 0)
        {
            return Result<IReadOnlyList<string>>.Success([]);
        }

        IReadOnlyList<string> owners = await _context.Products
            .AsNoTracking()
            .Where(p => query.ProductIds.Contains(p.Id) && p.OwnerPluginId != null)
            .Select(p => p.OwnerPluginId!)
            .Distinct()
            .ToListAsync(ct);

        return Result<IReadOnlyList<string>>.Success(owners);
    }
}
