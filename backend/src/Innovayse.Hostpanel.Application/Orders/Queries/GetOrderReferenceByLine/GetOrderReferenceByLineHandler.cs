using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Orders.Common;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Orders.Queries.GetOrderReferenceByLine;

/// <summary>Handles <see cref="GetOrderReferenceByLineQuery"/>: finds the order of one order line.</summary>
public sealed class GetOrderReferenceByLineHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    public GetOrderReferenceByLineHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The order line.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The order of the line, or <c>ORDER_NOT_FOUND</c> when no order holds it.</returns>
    public async Task<Result<OrderReferenceDto>> HandleAsync(GetOrderReferenceByLineQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var lines = from item in _context.OrderItems.AsNoTracking()
                    join order in _context.Orders.AsNoTracking() on item.OrderId equals order.Id
                    where item.Id == query.OrderItemId
                    select new OrderReferenceDto(order.Id, order.OrderNumber);

        var reference = await lines.FirstOrDefaultAsync(ct);
        return reference is null
            ? Result<OrderReferenceDto>.FailureCode(HostpanelErrorCodes.ORDER_NOT_FOUND)
            : Result<OrderReferenceDto>.Success(reference);
    }
}
