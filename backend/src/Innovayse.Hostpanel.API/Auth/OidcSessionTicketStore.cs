using System.Security.Cryptography;
using Innovayse.Hostpanel.Infrastructure.Auth;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Shared.Constants;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace Innovayse.Hostpanel.API.Auth;

/// <summary>
/// Keeps the generic OpenID Connect cookie sessions on the server: the cookie carries only an opaque random key,
/// and the serialized authentication ticket sits in the <c>OidcSessions</c> table under it.
/// </summary>
/// <remarks>
/// Registered as a singleton (the cookie options hold one), so it opens a scope per call to reach the scoped
/// database context. Deleting a row ends the session on the very next request, which is what a revoke and a
/// back-channel logout do.
/// </remarks>
public sealed class OidcSessionTicketStore : ITicketStore
{
    /// <summary>The claim the provider's own session id travels in, kept on the row so a back-channel logout can name it.</summary>
    private const string ProviderSessionClaim = "sid";

    /// <summary>Raw bytes of the random key; 32 bytes is 256 bits, far beyond guessing.</summary>
    private const int KeyBytes = 32;

    /// <summary>Opens the scope each call runs its database work in.</summary>
    private readonly IServiceScopeFactory _scopes;

    /// <summary>The clock, so expiry is testable and consistent.</summary>
    private readonly TimeProvider _clock;

    /// <summary>The lifetime a ticket without its own expiry gets.</summary>
    private readonly TimeSpan _defaultLifetime;

    /// <summary>Initializes a new instance of the <see cref="OidcSessionTicketStore"/> class.</summary>
    /// <param name="scopes">Opens the scope each call runs its database work in.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="defaultLifetime">The lifetime a ticket without its own expiry gets.</param>
    public OidcSessionTicketStore(IServiceScopeFactory scopes, TimeProvider clock, TimeSpan defaultLifetime)
    {
        _scopes = scopes;
        _clock = clock;
        _defaultLifetime = defaultLifetime;
    }

    /// <inheritdoc/>
    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = Base64Url(RandomNumberGenerator.GetBytes(KeyBytes));
        var now = _clock.GetUtcNow();

        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Lazy cleanup: expired sessions are never read again, so they are removed as new ones arrive rather than by a job.
        await db.Set<OidcSession>().Where(s => s.ExpiresAt <= now).ExecuteDeleteAsync();

        db.Set<OidcSession>().Add(new OidcSession
        {
            Id = key,
            Subject = ticket.Principal.FindFirst(JwtClaims.Sub)?.Value ?? string.Empty,
            ProviderSessionId = ticket.Principal.FindFirst(ProviderSessionClaim)?.Value,
            Ticket = TicketSerializer.Default.Serialize(ticket),
            CreatedAt = now,
            ExpiresAt = ticket.Properties.ExpiresUtc ?? now + _defaultLifetime,
        });
        await db.SaveChangesAsync();
        return key;
    }

    /// <inheritdoc/>
    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = _clock.GetUtcNow();
        var bytes = TicketSerializer.Default.Serialize(ticket);
        var expires = ticket.Properties.ExpiresUtc ?? now + _defaultLifetime;
        await db.Set<OidcSession>()
            .Where(s => s.Id == key)
            .ExecuteUpdateAsync(set => set
                .SetProperty(s => s.Ticket, bytes)
                .SetProperty(s => s.ExpiresAt, expires));
    }

    /// <inheritdoc/>
    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.Set<OidcSession>().AsNoTracking().FirstOrDefaultAsync(s => s.Id == key);
        if (row is null)
        {
            return null;
        }

        if (row.ExpiresAt <= _clock.GetUtcNow())
        {
            await db.Set<OidcSession>().Where(s => s.Id == key).ExecuteDeleteAsync();
            return null;
        }

        return TicketSerializer.Default.Deserialize(row.Ticket);
    }

    /// <inheritdoc/>
    public async Task RemoveAsync(string key)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Set<OidcSession>().Where(s => s.Id == key).ExecuteDeleteAsync();
    }

    /// <summary>Encodes bytes as unpadded URL-safe base64.</summary>
    /// <param name="bytes">The bytes to encode.</param>
    /// <returns>The encoded text.</returns>
    private static string Base64Url(byte[] bytes)
    {
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
