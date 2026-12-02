using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.Infrastructure.Auth;

/// <summary>
/// Ends every browser session the generic OpenID Connect provider opened for a person, by deleting
/// their <see cref="OidcSession"/> rows: the next request carrying one of those cookies finds no ticket and is anonymous.
/// </summary>
public sealed class OidcSessionRevoker : ISessionRevoker
{
    /// <summary>The database holding the session rows.</summary>
    private readonly AppDbContext _db;

    /// <summary>Initializes a new instance of the <see cref="OidcSessionRevoker"/> class.</summary>
    /// <param name="db">The database holding the session rows.</param>
    public OidcSessionRevoker(AppDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc/>
    public async Task RevokeAllAsync(string subject, CancellationToken ct)
    {
        await _db.Set<OidcSession>().Where(s => s.Subject == subject).ExecuteDeleteAsync(ct);
    }
}
