using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Clients;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Infrastructure.Persistence;

/// <summary>EF Core implementation of <see cref="IBillingClientReader"/>: a no-tracking read of the clients table.</summary>
public sealed class BillingClientReader : IBillingClientReader
{
    /// <summary>The application DbContext.</summary>
    private readonly AppDbContext _db;

    /// <summary>Initializes a new instance of the <see cref="BillingClientReader"/> class.</summary>
    /// <param name="db">The application DbContext.</param>
    public BillingClientReader(AppDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Client>> FindAsync(IReadOnlyCollection<int> clientIds, CancellationToken ct) =>
        await _db.Clients.AsNoTracking().Where(c => clientIds.Contains(c.Id)).ToListAsync(ct);
}
