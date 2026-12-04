using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Domain.Servers.Enums;
using Innovayse.Hostpanel.Infrastructure.Plugins;

namespace Innovayse.Hostpanel.Integration.Tests.Products;

/// <summary>
/// <see cref="ProductResellerSupport"/> against real plugin manifests: a product may provision resellers only when its server group holds
/// servers and the panel plugin behind every one of them declares <c>provisioningPanelReseller</c>.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ProductResellerSupportTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A group whose server is on a plugin that declares the capability supports resellers.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Supports_GroupOnADeclaringPlugin_IsTrueAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(
            factory, typeof(FakeResellerPanelPlugin), extraCapabilities: [PluginCapabilities.ProvisioningPanelReseller]);
        var groupId = await GroupWithServerAsync(harness);

        var supported = await Support(harness).SupportsAsync(groupId, CancellationToken.None);

        supported.Should().BeTrue();
    }

    /// <summary>A group whose server is on a plugin without the capability does not.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Supports_GroupOnAPluginWithoutTheCapability_IsFalseAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakePanelPlugin));
        var groupId = await GroupWithServerAsync(harness);

        var supported = await Support(harness).SupportsAsync(groupId, CancellationToken.None);

        supported.Should().BeFalse();
    }

    /// <summary>A product with no group, and a group with no servers, cannot name a panel, so neither supports resellers.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Supports_NoGroupOrEmptyGroup_IsFalseAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(
            factory, typeof(FakeResellerPanelPlugin), extraCapabilities: [PluginCapabilities.ProvisioningPanelReseller]);
        var empty = ServerGroup.Create($"empty-{Guid.NewGuid():N}", ServerFillType.LeastFull);
        harness.Db.ServerGroups.Add(empty);
        await harness.Db.SaveChangesAsync(CancellationToken.None);

        (await Support(harness).SupportsAsync(null, CancellationToken.None)).Should().BeFalse();
        (await Support(harness).SupportsAsync(empty.Id, CancellationToken.None)).Should().BeFalse();
    }

    /// <summary>Builds the check over the harness's database and plugin registry.</summary>
    /// <param name="harness">The installed plugin and its stored server.</param>
    /// <returns>The check.</returns>
    private static ProductResellerSupport Support(PanelPluginHarness harness)
    {
        return new ProductResellerSupport(harness.Db, harness.Resolver, harness.Registry);
    }

    /// <summary>Stores a group and puts the harness's server in it.</summary>
    /// <param name="harness">The installed plugin and its stored server.</param>
    /// <returns>The group's id.</returns>
    private static async Task<int> GroupWithServerAsync(PanelPluginHarness harness)
    {
        var group = ServerGroup.Create($"group-{Guid.NewGuid():N}", ServerFillType.LeastFull);
        harness.Db.ServerGroups.Add(group);
        await harness.Db.SaveChangesAsync(CancellationToken.None);
        harness.Server.AssignToGroup(group.Id);
        await harness.Db.SaveChangesAsync(CancellationToken.None);
        return group.Id;
    }
}
