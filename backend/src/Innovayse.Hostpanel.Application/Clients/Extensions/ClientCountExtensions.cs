using Innovayse.Hostpanel.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Clients.Extensions;

/// <summary>Counts client rows, for the instance limit that other modules ask the Clients module about.</summary>
public static class ClientCountExtensions
{
    /// <summary>Counts every client row. There is no soft delete, so every row is a place taken, whatever the client's status.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How many clients the installation holds.</returns>
    public static Task<int> CountClientsAsync(this IHostpanelDbContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Clients.AsNoTracking().CountAsync(ct);
    }
}
