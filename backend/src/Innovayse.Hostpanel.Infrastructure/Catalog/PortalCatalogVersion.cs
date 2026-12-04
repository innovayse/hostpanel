using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Infrastructure.Auth.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Innovayse.Hostpanel.Infrastructure.Catalog;

/// <summary>
/// Keeps the public catalogue version in the Redis the client portal caches the catalogue in.
/// </summary>
/// <remarks>
/// The key is a contract with <c>client/server/utils/catalog-version.ts</c>. Change both together.
/// </remarks>
public sealed class PortalCatalogVersion : ICatalogVersionStamp, IDisposable
{
    /// <summary>Key of the counter the portal puts into its cache keys.</summary>
    public const string VersionKey = "hostpanel:portal-catalog-version";

    /// <summary>How long a save waits for Redis before it goes on without raising the version.</summary>
    private static readonly TimeSpan RaiseLimit = TimeSpan.FromSeconds(1);

    /// <summary>The connection, opened on first use so the API starts while Redis is still coming up.</summary>
    private readonly Lazy<Task<ConnectionMultiplexer>> _connection;

    /// <summary>Where a failed raise is reported.</summary>
    private readonly ILogger<PortalCatalogVersion> _logger;

    /// <summary>Initializes a new instance of the <see cref="PortalCatalogVersion"/> class.</summary>
    /// <param name="options">The portal's Redis, the one its sessions are kept in.</param>
    /// <param name="logger">Where a failed raise is reported.</param>
    public PortalCatalogVersion(IOptions<PortalSessionOptions> options, ILogger<PortalCatalogVersion> logger)
    {
        ArgumentNullException.ThrowIfNull(options);

        var configuration = ConfigurationOptions.Parse(options.Value.RedisConnection);
        // Keep retrying in the background instead of failing the first call while Redis restarts.
        configuration.AbortOnConnectFail = false;
        // Started on the pool: what the client does before its first await must count against the limit, not precede it.
        _connection = new Lazy<Task<ConnectionMultiplexer>>(() => Task.Run(() => ConnectionMultiplexer.ConnectAsync(configuration)));
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task RaiseAsync(CancellationToken ct)
    {
        try
        {
            // One limit for connecting and writing together.
            await IncrementAsync().WaitAsync(RaiseLimit, ct);
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            _logger.LogWarning(ex, "The portal catalogue version was not raised; guests see the change once the cache expires.");
        }
    }

    /// <summary>Raises the counter, once the connection is there.</summary>
    /// <returns>A task that completes when Redis has answered.</returns>
    private async Task IncrementAsync()
    {
        var connection = await _connection.Value;
        await connection.GetDatabase().StringIncrementAsync(VersionKey);
    }

    /// <summary>Closes the connection when one was opened.</summary>
    public void Dispose()
    {
        if (_connection.IsValueCreated && _connection.Value.IsCompletedSuccessfully)
        {
            _connection.Value.Result.Dispose();
        }
    }
}
