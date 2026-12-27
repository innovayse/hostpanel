using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Application.Admin.Servers.Queries.GetServerNameservers;

/// <summary>Handles <see cref="GetServerNameserversQuery"/>.</summary>
public sealed class GetServerNameserversHandler
{
    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>Initializes the handler.</summary>
    /// <param name="context">The module's data context.</param>
    public GetServerNameserversHandler(IHostpanelDbContext context)
    {
        _context = context;
    }

    /// <summary>Handles the query.</summary>
    /// <param name="query">The server to read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The host names that are set, in order; empty when the server has none or does not exist. Never refuses.</returns>
    public async Task<Result<IReadOnlyList<string>>> HandleAsync(GetServerNameserversQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var server = await _context.Servers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == query.ServerId, ct);
        if (server is null)
        {
            return Result<IReadOnlyList<string>>.Success([]);
        }

        string?[] names = [server.Ns1Hostname, server.Ns2Hostname, server.Ns3Hostname, server.Ns4Hostname, server.Ns5Hostname];
        IReadOnlyList<string> set = [.. names.OfType<string>().Where(name => !string.IsNullOrWhiteSpace(name))];
        return Result<IReadOnlyList<string>>.Success(set);
    }
}
