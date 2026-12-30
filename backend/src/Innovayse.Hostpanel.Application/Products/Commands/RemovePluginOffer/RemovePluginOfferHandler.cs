using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Products.Commands.RemovePluginOffer;

/// <summary>Handles <see cref="RemovePluginOfferCommand"/>.</summary>
public sealed class RemovePluginOfferHandler
{
    /// <summary>The database.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes a new instance of the <see cref="RemovePluginOfferHandler"/> class.</summary>
    /// <param name="context">The database.</param>
    public RemovePluginOfferHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>Retires the product of the offer.</summary>
    /// <param name="cmd">Which product.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Success, or <c>PRODUCT_NOT_FOUND</c> when no plugin offer has that product.</returns>
    public async Task<Result> HandleAsync(RemovePluginOfferCommand cmd, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cmd);

        var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == cmd.ProductId && p.OwnerPluginId != null, ct);
        if (product is null)
        {
            return Result.FailureCode(HostpanelErrorCodes.PRODUCT_NOT_FOUND);
        }

        product.RemoveOffer();
        await _context.SaveChangesAsync(ct);
        return Result.Success();
    }
}
