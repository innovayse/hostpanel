using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Services.Common;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Services.Queries.GetServiceBrief;

/// <summary>Handles <see cref="GetServiceBriefQuery"/> with one read.</summary>
public sealed class GetServiceBriefHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    public GetServiceBriefHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>Reads the brief.</summary>
    /// <param name="query">The service.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The brief, or <c>SERVICE_NOT_FOUND</c> when the id names no service.</returns>
    public async Task<Result<ServiceBriefDto>> HandleAsync(GetServiceBriefQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var brief = await _context.ClientServices.AsNoTracking()
            .Where(s => s.Id == query.ServiceId)
            .Select(s => new ServiceBriefDto(s.Id, s.ClientId, s.Status, s.BillingCycle))
            .FirstOrDefaultAsync(ct);

        return brief is null
            ? Result<ServiceBriefDto>.FailureCode(HostpanelErrorCodes.SERVICE_NOT_FOUND)
            : Result<ServiceBriefDto>.Success(brief);
    }
}
