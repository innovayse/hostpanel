using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Services.Queries.GetServiceOptions;

/// <summary>Handles <see cref="GetServiceOptionsQuery"/>: reads the options a service runs with, in the order they were chosen.</summary>
public sealed class GetServiceOptionsHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    public GetServiceOptionsHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The service to read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The service's options, empty when it has none, or <c>SERVICE_NOT_FOUND</c>.</returns>
    public async Task<Result<IReadOnlyList<ServiceOptionDto>>> HandleAsync(GetServiceOptionsQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        // Read-only, so no tracking is needed.
        var service = await _context.ClientServices
            .AsNoTracking()
            .Where(s => s.Id == query.ServiceId)
            .Select(s => new
            {
                Options = s.Options
                    .OrderBy(o => o.Id)
                    .Select(o => new ServiceOptionDto(
                        o.ProductOptionGroupId, o.ProductOptionId, o.GroupName, o.OptionName, o.Quantity, o.TextValue, o.RecurringAmount))
                    .ToList(),
            })
            .FirstOrDefaultAsync(ct);

        return service is null
            ? Result<IReadOnlyList<ServiceOptionDto>>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND)
            : Result<IReadOnlyList<ServiceOptionDto>>.Success(service.Options);
    }
}
