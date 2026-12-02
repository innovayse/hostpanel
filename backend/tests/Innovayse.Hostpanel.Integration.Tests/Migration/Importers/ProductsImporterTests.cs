using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Application.Migration.Common;
using Innovayse.Hostpanel.Application.Migration.Importers;
using Innovayse.Hostpanel.Application.Migration.Pull;
using Innovayse.Hostpanel.Domain.Migration.Enums;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Integration.Tests.Migration.Importers;

/// <summary>
/// <see cref="ProductsImporter"/>, driven end to end through <c>MigrationPullWorker.RunAsync</c>
/// against a <see cref="FakeMigrationPullSource"/>: creates a missing product group, then a
/// product deduplicated by name.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ProductsImporterTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A group and product not already known are both created.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RunAsync_Products_CreatesTheGroupAndProductAsync()
    {
        var source = new FakeMigrationPullSource { Totals = MigrationSourceTotals.Empty with { Hosting = new MigrationHostingTotals(Products: 1) } };
        using var host = MigrationTestSeeds.HostWithFakeSource(factory, source);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var job = await MigrationTestSeeds.SeedJobSelectingOnlyAsync(context, MigrationEntityType.Products);
        var marker = Guid.NewGuid().ToString("N");
        var productName = $"product-{marker}";
        source.SetDatasetJson("product_groups", $$"""
            [{"Id":1,"Name":"group-{{marker}}","Description":null}]
            """);
        source.SetDatasetJson("products", $$"""
            [{"Id":1,"GroupId":1,"Name":"{{productName}}","Description":null,"Type":"hostingaccount","MonthlyPrice":9.99,"AnnualPrice":99.99}]
            """);

        var worker = scope.ServiceProvider.GetRequiredService<MigrationPullWorker>();
        await worker.RunAsync(job.Id, CancellationToken.None);

        var product = await context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Name == productName);
        Assert.NotNull(product);

        // Idempotent re-import: a product matched by name is skipped on the second pass.
        var job2 = await MigrationTestSeeds.SeedJobSelectingOnlyAsync(context, MigrationEntityType.Products);
        await worker.RunAsync(job2.Id, CancellationToken.None);

        var products = await context.Products.AsNoTracking().Where(p => p.Name == productName).ToListAsync();
        Assert.Single(products);
    }

    /// <summary>
    /// A product that would pass the instance limit is skipped as <c>InstanceLimitReached</c> and is not created; with room under the
    /// limit it is imported, and a product the install already has is still reported as existing at the limit.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RunAsync_ProductBeyondTheInstanceLimit_IsSkippedAsInstanceLimitReachedAsync()
    {
        var source = new FakeMigrationPullSource { Totals = MigrationSourceTotals.Empty with { Hosting = new MigrationHostingTotals(Products: 1) } };
        using var host = MigrationTestSeeds.HostWithFakeSource(factory, source);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var limits = host.Services.GetRequiredService<IOptions<LimitsOptions>>().Value;
        var worker = scope.ServiceProvider.GetRequiredService<MigrationPullWorker>();
        var marker = Guid.NewGuid().ToString("N");
        var productName = $"limited-product-{marker}";
        source.SetDatasetJson("product_groups", $$"""
            [{"Id":1,"Name":"group-{{marker}}","Description":null}]
            """);
        source.SetDatasetJson("products", $$"""
            [{"Id":1,"GroupId":1,"Name":"{{productName}}","Description":null,"Type":"hostingaccount","MonthlyPrice":9.99,"AnnualPrice":99.99}]
            """);

        limits.MaxProducts = await context.Products.AsNoTracking().CountAsync();
        var refused = await MigrationTestSeeds.SeedJobSelectingOnlyAsync(context, MigrationEntityType.Products);
        await worker.RunAsync(refused.Id, CancellationToken.None);

        var log = await context.MigrationLogs.AsNoTracking().SingleAsync(l => l.JobId == refused.Id);
        Assert.Equal(MigrationLogAction.Skipped, log.Action);
        Assert.Equal(MigrationSkipReason.InstanceLimitReached, log.SkipReason);
        Assert.False(await context.Products.AsNoTracking().AnyAsync(p => p.Name == productName));

        limits.MaxProducts += 1;
        var accepted = await MigrationTestSeeds.SeedJobSelectingOnlyAsync(context, MigrationEntityType.Products);
        await worker.RunAsync(accepted.Id, CancellationToken.None);

        Assert.True(await context.Products.AsNoTracking().AnyAsync(p => p.Name == productName));

        var again = await MigrationTestSeeds.SeedJobSelectingOnlyAsync(context, MigrationEntityType.Products);
        await worker.RunAsync(again.Id, CancellationToken.None);

        var existing = await context.MigrationLogs.AsNoTracking().SingleAsync(l => l.JobId == again.Id);
        Assert.Equal(MigrationSkipReason.AlreadyExists, existing.SkipReason);
    }

    /// <summary>
    /// A cycle the source does not sell arrives as a null price and gets no price row; the cycle
    /// it sells gets its price.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RunAsync_ProductNotSoldAnnually_GetsOnlyTheMonthlyPriceAsync()
    {
        var source = new FakeMigrationPullSource { Totals = MigrationSourceTotals.Empty with { Hosting = new MigrationHostingTotals(Products: 1) } };
        using var host = MigrationTestSeeds.HostWithFakeSource(factory, source);
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var job = await MigrationTestSeeds.SeedJobSelectingOnlyAsync(context, MigrationEntityType.Products);
        var marker = Guid.NewGuid().ToString("N");
        var productName = $"product-{marker}";
        source.SetDatasetJson("product_groups", $$"""
            [{"Id":1,"Name":"group-{{marker}}","Description":null}]
            """);
        source.SetDatasetJson("products", $$"""
            [{"Id":1,"GroupId":1,"Name":"{{productName}}","Description":null,"Type":"hostingaccount","MonthlyPrice":4.5,"AnnualPrice":null}]
            """);

        var worker = scope.ServiceProvider.GetRequiredService<MigrationPullWorker>();
        await worker.RunAsync(job.Id, CancellationToken.None);

        var product = await context.Products.AsNoTracking().Include(p => p.Prices)
            .SingleAsync(p => p.Name == productName);
        var price = Assert.Single(product.Prices);
        Assert.Equal(BillingCycle.Monthly, price.Cycle);
        Assert.Equal(4.5m, price.Amount);
    }
}
