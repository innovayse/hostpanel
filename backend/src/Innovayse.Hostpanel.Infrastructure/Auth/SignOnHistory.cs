using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Infrastructure.Auth;

/// <summary>Keeps <see cref="SignOnRecord"/> rows in this product's own database.</summary>
public sealed class SignOnHistory : ISignOnHistory
{
    /// <summary>The database holding the rows.</summary>
    private readonly AppDbContext _db;

    /// <summary>Initializes a new instance of the <see cref="SignOnHistory"/> class.</summary>
    /// <param name="db">The database holding the rows.</param>
    public SignOnHistory(AppDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc/>
    public async Task RecordAsync(string subject, DateTimeOffset signedInAt, CancellationToken ct)
    {
        // One upsert, so two sign-ins of one person arriving together cannot both insert, and an older one never
        // overwrites a newer one.
        var moment = signedInAt.ToUniversalTime();
        await _db.Database.ExecuteSqlAsync(
            $"""INSERT INTO "SignOnRecords" ("Subject", "LastSignedInAt") VALUES ({subject}, {moment}) ON CONFLICT ("Subject") DO UPDATE SET "LastSignedInAt" = EXCLUDED."LastSignedInAt" WHERE "SignOnRecords"."LastSignedInAt" < EXCLUDED."LastSignedInAt" """,
            ct);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<string, DateTimeOffset>> GetLastSignInsAsync(
        IReadOnlyCollection<string> subjects, CancellationToken ct)
    {
        if (subjects.Count == 0)
        {
            return new Dictionary<string, DateTimeOffset>();
        }

        return await _db.SignOnRecords
            .AsNoTracking()
            .Where(x => subjects.Contains(x.Subject))
            .ToDictionaryAsync(x => x.Subject, x => x.LastSignedInAt, ct);
    }
}
