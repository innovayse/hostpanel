using Innovayse.Hostpanel.Infrastructure.Auth.Settings;
using Innovayse.Hostpanel.Infrastructure.Catalog;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Testcontainers.Redis;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Catalog;

/// <summary>
/// <see cref="PortalCatalogVersion"/> against a real Redis container, in the key the client portal reads
/// (<c>client/server/utils/catalog-version.ts</c>).
/// </summary>
public sealed class PortalCatalogVersionTests : IAsyncLifetime
{
    /// <summary>The Redis the portal and the API share.</summary>
    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    /// <summary>Starts Redis.</summary>
    /// <returns>A task that completes once Redis is reachable.</returns>
    public Task InitializeAsync() => _redis.StartAsync();

    /// <summary>Removes the container.</summary>
    /// <returns>A task that completes once the container is gone.</returns>
    public async Task DisposeAsync() => await _redis.DisposeAsync();

    /// <summary>Builds the stamp for a connection string.</summary>
    /// <param name="redis">The connection string.</param>
    /// <returns>The stamp.</returns>
    private static PortalCatalogVersion Create(string redis) =>
        new(Options.Create(new PortalSessionOptions { RedisConnection = redis }), NullLogger<PortalCatalogVersion>.Instance);

    /// <summary>Each raise moves the counter the portal reads.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RaiseAsync_IncrementsThePortalKeyAsync()
    {
        using var stamp = Create(_redis.GetConnectionString());
        await using var connection = await ConnectionMultiplexer.ConnectAsync(_redis.GetConnectionString());

        await stamp.RaiseAsync(CancellationToken.None);
        await stamp.RaiseAsync(CancellationToken.None);

        ((string?)await connection.GetDatabase().StringGetAsync("hostpanel:portal-catalog-version")).Should().Be("2");
    }

    /// <summary>A Redis that cannot be reached does not fail the save that raised the version.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RaiseAsync_WithRedisDownDoesNotThrowAsync()
    {
        using var stamp = Create("127.0.0.1:1,connectTimeout=200,asyncTimeout=200,syncTimeout=200");

        var raise = () => stamp.RaiseAsync(CancellationToken.None);

        await raise.Should().NotThrowAsync();
    }

    /// <summary>A save waits for an unreachable Redis for a moment only, whatever the client's own timeouts are.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RaiseAsync_WithRedisDownGivesUpQuicklyAsync()
    {
        using var stamp = Create("127.0.0.1:1,connectTimeout=10000,asyncTimeout=10000,syncTimeout=10000");

        var started = System.Diagnostics.Stopwatch.StartNew();
        await stamp.RaiseAsync(CancellationToken.None);

        started.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(3));
    }
}
