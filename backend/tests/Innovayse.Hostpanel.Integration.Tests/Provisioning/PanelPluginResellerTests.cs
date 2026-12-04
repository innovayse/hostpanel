using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// The reseller branch of <see cref="Innovayse.Hostpanel.Infrastructure.Provisioning.PanelPluginProvisioningProvider.ProvisionAsync"/>:
/// an order that asks for a reseller reaches <c>CreateResellerAsync</c> of a plugin that declares <c>provisioningPanelReseller</c> and
/// never <c>CreateAccountAsync</c>; an ordinary order never reaches the reseller call; and a plugin that does not declare the capability
/// is refused before it is called, so a reseller is never quietly created as an ordinary account.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PanelPluginResellerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A reseller order is created through the reseller operation and answers its reference.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_AsReseller_UsesTheResellerCreateAsync()
    {
        using var harness = await Resellers();
        harness.Script.Create = PanelCreateResult.Created("ordinary-account");
        harness.Script.CreateReseller = PanelCreateResult.Created("reseller-account");

        var result = await harness.Provider().ProvisionAsync(Order(asReseller: true), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.Created);
        result.ProvisioningRef.Should().Be("reseller-account");
        var context = harness.Script.Received.Should().ContainSingle().Which.Should().BeOfType<PanelCreateAccountContext>().Which;
        context.Username.Should().Be("alice");
        context.Package.Name.Should().Be("Basic");
    }

    /// <summary>An ordinary order on a plugin that supports resellers still creates an ordinary account.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_NotAsReseller_UsesTheOrdinaryCreateAsync()
    {
        using var harness = await Resellers();
        harness.Script.Create = PanelCreateResult.Created("ordinary-account");
        harness.Script.CreateReseller = PanelCreateResult.Created("reseller-account");

        var result = await harness.Provider().ProvisionAsync(Order(asReseller: false), CancellationToken.None);

        result.ProvisioningRef.Should().Be("ordinary-account");
    }

    /// <summary>A reseller order for a plugin that does not declare the capability is refused without calling the plugin.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_AsReseller_UndeclaredPlugin_IsRefusedWithoutACallAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakePanelPlugin));

        var act = () => harness.Provider().ProvisionAsync(Order(asReseller: true), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PRODUCT_RESELLER_NOT_SUPPORTED);
        harness.Script.Received.Should().BeEmpty();
    }

    /// <summary>An account that already exists under the reseller's user name is adopted like an ordinary one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_AsReseller_AlreadyExisting_IsAdoptedAsync()
    {
        using var harness = await Resellers();
        harness.Script.CreateReseller = PanelCreateResult.AlreadyExists("reseller-old", "example.com");

        var result = await harness.Provider().ProvisionAsync(Order(asReseller: true), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.AlreadyExists);
        result.ProvisioningRef.Should().Be("reseller-old");
    }

    /// <summary>Installs a plugin that declares the reseller capability and stores a server on its module.</summary>
    /// <returns>The harness; dispose it when the test ends.</returns>
    private Task<PanelPluginHarness> Resellers()
    {
        return PanelPluginHarness.CreateAsync(
            factory, typeof(FakeResellerPanelPlugin), extraCapabilities: [PluginCapabilities.ProvisioningPanelReseller]);
    }

    /// <summary>Builds the order a service is provisioned with: service 7, client 3.</summary>
    /// <param name="asReseller">Whether the order asks for a reseller account.</param>
    /// <returns>The order.</returns>
    private static ProvisionAccountOrder Order(bool asReseller)
    {
        return new ProvisionAccountOrder(7, "example.com", "alice", "pw-secret-1", "Basic", 3, "owner@example.test", "Olga Owner")
        {
            AsReseller = asReseller,
        };
    }
}
