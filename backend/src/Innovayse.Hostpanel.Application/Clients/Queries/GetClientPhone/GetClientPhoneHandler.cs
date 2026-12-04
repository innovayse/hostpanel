using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Clients.Queries.GetClientPhone;

/// <summary>Handles <see cref="GetClientPhoneQuery"/>: reads the phone number stored on a client record.</summary>
public sealed class GetClientPhoneHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    public GetClientPhoneHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The client record.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The phone number, or <see langword="null"/> when the record has none or does not exist. Never refuses.</returns>
    public async Task<Result<string?>> HandleAsync(GetClientPhoneQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var phone = await _context.Clients.AsNoTracking()
            .Where(c => c.Id == query.ClientId)
            .Select(c => c.Phone)
            .FirstOrDefaultAsync(ct);

        return Result<string?>.Success(phone);
    }
}
