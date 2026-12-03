using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Products.Commands.CreateProduct;
using Innovayse.Hostpanel.Application.Products.Commands.UpdateProduct;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Domain.Servers.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Products;

/// <summary>
/// The reseller setting of a product through <see cref="CreateProductCommand"/> and <see cref="UpdateProductCommand"/>: stored when the
/// panel behind the product's server group supports resellers, refused with <c>PRODUCT_RESELLER_NOT_SUPPORTED</c> when it does not, kept
/// by an update that leaves it out, and never asked of a product that does not use it.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ProductResellerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A reseller product on a group whose panel supports resellers is stored with the setting on.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Create_WhenSupported_StoresTheSettingAsync()
    {
        using var host = Host(supported: true);
        var (productGroupId, serverGroupId) = await SeedAsync(host);

        var created = await Bus(host, b => b.InvokeAsync<Result<int>>(Create(productGroupId, serverGroupId, asReseller: true), CancellationToken.None));

        created.IsSuccess.Should().BeTrue();
        (await StoredAsync(host, created.Value)).ProvisionAsReseller.Should().BeTrue();
    }

    /// <summary>A reseller product on a group whose panel cannot create resellers is refused, and nothing is stored.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Create_WhenNotSupported_IsRefusedAsync()
    {
        using var host = Host(supported: false);
        var (productGroupId, serverGroupId) = await SeedAsync(host);

        var created = await Bus(host, b => b.InvokeAsync<Result<int>>(Create(productGroupId, serverGroupId, asReseller: true), CancellationToken.None));

        created.IsFailure.Should().BeTrue();
        created.ErrorCode.Should().Be(HostpanelErrorCodes.PRODUCT_RESELLER_NOT_SUPPORTED);
    }

    /// <summary>A product that does not ask for resellers is never held to the rule, whatever its panel supports.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Create_WithoutTheSetting_IsNeverRefusedAsync()
    {
        using var host = Host(supported: false);
        var (productGroupId, serverGroupId) = await SeedAsync(host);

        var created = await Bus(host, b => b.InvokeAsync<Result<int>>(Create(productGroupId, serverGroupId, asReseller: false), CancellationToken.None));

        created.IsSuccess.Should().BeTrue();
        (await StoredAsync(host, created.Value)).ProvisionAsReseller.Should().BeFalse();
    }

    /// <summary>An update may turn the setting on where it is supported, and an update that leaves it out keeps it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Update_TurnsItOnAndAnUpdateWithoutItKeepsItAsync()
    {
        using var host = Host(supported: true);
        var (productGroupId, serverGroupId) = await SeedAsync(host);
        var id = (await Bus(host, b => b.InvokeAsync<Result<int>>(Create(productGroupId, serverGroupId, asReseller: false), CancellationToken.None))).Value;

        var on = await Bus(host, b => b.InvokeAsync<Result>(Update(id, serverGroupId, asReseller: true), CancellationToken.None));
        var kept = await Bus(host, b => b.InvokeAsync<Result>(Update(id, serverGroupId, asReseller: null), CancellationToken.None));

        on.IsSuccess.Should().BeTrue();
        kept.IsSuccess.Should().BeTrue();
        (await StoredAsync(host, id)).ProvisionAsReseller.Should().BeTrue();
    }

    /// <summary>An update that omits the setting is still refused when the stored setting meets a product with no server group to name a panel.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Update_AResellerProductLeavingItsGroup_IsRefusedAsync()
    {
        using var host = Host(supported: true);
        var (productGroupId, serverGroupId) = await SeedAsync(host);
        var id = (await Bus(host, b => b.InvokeAsync<Result<int>>(Create(productGroupId, serverGroupId, asReseller: true), CancellationToken.None))).Value;

        var moved = await Bus(host, b => b.InvokeAsync<Result>(Update(id, serverGroupId: null, asReseller: null), CancellationToken.None));

        moved.IsFailure.Should().BeTrue();
        moved.ErrorCode.Should().Be(HostpanelErrorCodes.PRODUCT_RESELLER_NOT_SUPPORTED);
    }

    /// <summary>Builds a host whose reseller check answers <paramref name="supported"/> for a product that names a server group.</summary>
    /// <param name="supported">The answer for a product with a server group.</param>
    /// <returns>The host; dispose it when the test ends.</returns>
    private WebApplicationFactory<Program> Host(bool supported)
    {
        return factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddScoped<IProductResellerSupport>(_ => new StubSupport(supported))));
    }

    /// <summary>Runs a call on the bus of a fresh scope of the host.</summary>
    /// <typeparam name="T">What the call answers.</typeparam>
    /// <param name="host">The host.</param>
    /// <param name="call">The call on the bus.</param>
    /// <returns>The answer.</returns>
    private static async Task<T> Bus<T>(WebApplicationFactory<Program> host, Func<IMessageBus, Task<T>> call)
    {
        using var scope = host.Services.CreateScope();
        return await call(scope.ServiceProvider.GetRequiredService<IMessageBus>());
    }

    /// <summary>Stores a product group and a server group.</summary>
    /// <param name="host">The host.</param>
    /// <returns>The two ids.</returns>
    private static async Task<(int ProductGroupId, int ServerGroupId)> SeedAsync(WebApplicationFactory<Program> host)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var productGroup = ProductGroup.Create($"reseller-{Guid.NewGuid():N}", null);
        var serverGroup = ServerGroup.Create($"reseller-servers-{Guid.NewGuid():N}", ServerFillType.LeastFull);
        context.ProductGroups.Add(productGroup);
        context.ServerGroups.Add(serverGroup);
        await context.SaveChangesAsync(CancellationToken.None);
        return (productGroup.Id, serverGroup.Id);
    }

    /// <summary>Reads a product as stored.</summary>
    /// <param name="host">The host.</param>
    /// <param name="id">The product id.</param>
    /// <returns>The product.</returns>
    private static async Task<Product> StoredAsync(WebApplicationFactory<Program> host, int id)
    {
        using var scope = host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>().Products.AsNoTracking().SingleAsync(p => p.Id == id);
    }

    /// <summary>Builds a create command.</summary>
    /// <param name="productGroupId">The product group.</param>
    /// <param name="serverGroupId">The server group.</param>
    /// <param name="asReseller">The setting.</param>
    /// <returns>The command.</returns>
    private static CreateProductCommand Create(int productGroupId, int serverGroupId, bool asReseller)
    {
        return new CreateProductCommand(
            productGroupId, $"Reseller {Guid.NewGuid():N}", null, null, null, "reseller-plan", ProductType.SharedHosting, null, serverGroupId,
            MonthlyPrice: 5m, AnnualPrice: 50m, ProvisionAsReseller: asReseller);
    }

    /// <summary>Builds an update command that changes nothing but the server group and the setting.</summary>
    /// <param name="id">The product id.</param>
    /// <param name="serverGroupId">The server group.</param>
    /// <param name="asReseller">The setting, or <see langword="null"/> to keep it.</param>
    /// <returns>The command.</returns>
    private static UpdateProductCommand Update(int id, int? serverGroupId, bool? asReseller)
    {
        return new UpdateProductCommand(
            id, "Reseller renamed", null, null, null, "reseller-plan", null, serverGroupId,
            MonthlyPrice: 5m, AnnualPrice: 50m, ProvisionAsReseller: asReseller);
    }

    /// <summary>A reseller check that supports every product that names a server group, and none that names none.</summary>
    /// <param name="Supported">The answer for a product with a server group.</param>
    private sealed record StubSupport(bool Supported) : IProductResellerSupport
    {
        /// <inheritdoc/>
        public Task<bool> SupportsAsync(int? serverGroupId, CancellationToken ct)
        {
            return Task.FromResult(Supported && serverGroupId is not null);
        }
    }
}
