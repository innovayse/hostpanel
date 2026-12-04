using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Support;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Persistence;

/// <summary>
/// <c>CatalogChangeInterceptor</c> against Postgres: a committed change to the catalogue raises the
/// version once, and an unrelated or rolled-back change does not.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class CatalogChangeTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Counts the raises instead of writing to Redis.</summary>
    private sealed class CountingStamp : ICatalogVersionStamp
    {
        /// <summary>How many times the version was raised.</summary>
        public int Raised { get; private set; }

        /// <inheritdoc/>
        public Task RaiseAsync(CancellationToken ct)
        {
            Raised++;
            return Task.CompletedTask;
        }
    }

    /// <summary>Opens a scope on a host whose only stamp is <paramref name="stamp"/>.</summary>
    /// <param name="stamp">The stamp to count with.</param>
    /// <returns>The scope.</returns>
    private IServiceScope ScopeWith(CountingStamp stamp) =>
        factory.WithWebHostBuilder(builder =>
                builder.ConfigureTestServices(services => services.AddSingleton<ICatalogVersionStamp>(stamp)))
            .Services.CreateScope();

    /// <summary>Saving a product group raises the version once.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SavingACatalogueChange_RaisesTheVersionOnceAsync()
    {
        var stamp = new CountingStamp();
        using var scope = ScopeWith(stamp);
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var before = stamp.Raised;

        context.ProductGroups.Add(ProductGroup.Create($"Group-{Guid.NewGuid():N}", null));
        await context.SaveChangesAsync(CancellationToken.None);

        (stamp.Raised - before).Should().Be(1);
    }

    /// <summary>Saving something the storefront does not list leaves the version alone.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SavingAnUnrelatedChange_DoesNotRaiseTheVersionAsync()
    {
        var stamp = new CountingStamp();
        using var scope = ScopeWith(stamp);
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var before = stamp.Raised;

        context.Departments.Add(Department.Create($"Support-{Guid.NewGuid():N}", "support@example.test"));
        await context.SaveChangesAsync(CancellationToken.None);

        (stamp.Raised - before).Should().Be(0);
    }

    /// <summary>Inside a transaction the version waits for the commit.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task SavingInATransaction_RaisesOnlyOnCommitAsync()
    {
        var stamp = new CountingStamp();
        using var scope = ScopeWith(stamp);
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var before = stamp.Raised;
        await using var transaction = await context.BeginTransactionAsync(CancellationToken.None);

        context.ProductGroups.Add(ProductGroup.Create($"Group-{Guid.NewGuid():N}", null));
        await context.SaveChangesAsync(CancellationToken.None);
        var beforeCommit = stamp.Raised - before;
        await transaction.CommitAsync();

        beforeCommit.Should().Be(0);
        (stamp.Raised - before).Should().Be(1);
    }

    /// <summary>A rolled-back change raises nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RollingBack_DoesNotRaiseTheVersionAsync()
    {
        var stamp = new CountingStamp();
        using var scope = ScopeWith(stamp);
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var before = stamp.Raised;
        await using var transaction = await context.BeginTransactionAsync(CancellationToken.None);

        context.ProductGroups.Add(ProductGroup.Create($"Group-{Guid.NewGuid():N}", null));
        await context.SaveChangesAsync(CancellationToken.None);
        await transaction.RollbackAsync();

        (stamp.Raised - before).Should().Be(0);
    }
}
