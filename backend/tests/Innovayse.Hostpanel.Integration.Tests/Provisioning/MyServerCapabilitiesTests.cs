using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Domain.Services.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <c>GET api/me/services/{id}/server/capabilities</c>: an active virtual server lists what the portal may offer, the console only when
/// its plugin declares the capability, and a service that is not an active virtual server is an ordinary answer with nothing to offer.
/// The platform itself is never asked.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class MyServerCapabilitiesTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The actions every active virtual server offers, as the portal names them.</summary>
    private static readonly string[] CoreActions = ["start", "stop", "reboot", "rebuild", "root-password", "usage"];

    /// <summary>An active virtual server whose plugin has no console offers the core actions and not the console.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ActiveVirtualServer_OffersTheCoreActionsAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-cap-plain");

        var response = await owner.Http.GetAsync($"{owner.Route}/capabilities");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("isVirtualServer").GetBoolean().Should().BeTrue();
        body.GetProperty("actions").EnumerateArray().Select(a => a.GetString()).Should().Equal(CoreActions);
        gateway.Received.Should().BeEmpty("the capabilities follow from the plugin's declaration, not from a call to the platform");
    }

    /// <summary>A plugin that declares the console capability adds the console.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ActiveVirtualServer_WithAConsolePlugin_OffersTheConsoleAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, "srv-cap-console", FakeVirtualServerModules.WithConsole);

        var body = await (await owner.Http.GetAsync($"{owner.Route}/capabilities")).Content.ReadFromJsonAsync<JsonElement>();

        body.GetProperty("actions").EnumerateArray().Select(a => a.GetString()).Should().Equal([.. CoreActions, "console"]);
    }

    /// <summary>The forced power off is offered only when the plugin declares it and the product allows it.</summary>
    /// <param name="module">The module of the server.</param>
    /// <param name="productAllows">Whether the product allows its clients the action.</param>
    /// <param name="offered">Whether the action is expected in the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(FakeVirtualServerModules.WithForcePowerOff, true, true)]
    [InlineData(FakeVirtualServerModules.WithForcePowerOff, false, false)]
    [InlineData(FakeVirtualServerModules.Plain, true, false)]
    public async Task ForcePowerOff_IsOfferedOnlyWhenPluginAndProductAllowAsync(string module, bool productAllows, bool offered)
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, $"srv-cap-poweroff-{offered}-{productAllows}", module);
        if (productAllows)
        {
            await VirtualServerTestSeeds.AllowClientForcePowerOffAsync(factory, owner.ServiceId);
        }

        var body = await (await owner.Http.GetAsync($"{owner.Route}/capabilities")).Content.ReadFromJsonAsync<JsonElement>();

        body.GetProperty("actions").EnumerateArray().Select(a => a.GetString()).Contains("force-power-off").Should().Be(offered);
    }

    /// <summary>A suspended or terminated virtual server offers nothing, and the portal hides its card.</summary>
    /// <param name="status">The service's status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(ServiceStatus.Suspended)]
    [InlineData(ServiceStatus.Terminated)]
    public async Task ServiceThatIsNotActive_OffersNothingAsync(ServiceStatus status)
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, $"srv-cap-{status}", status: status);

        var response = await owner.Http.GetAsync($"{owner.Route}/capabilities");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("isVirtualServer").GetBoolean().Should().BeFalse();
        body.GetProperty("actions").GetArrayLength().Should().Be(0);
    }

    /// <summary>A hosting service is not a virtual server: nothing to offer, and no refusal.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ServiceThatIsNotAVirtualServer_OffersNothingAsync()
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, "srv-cap-hosting", TestPanelModules.Primary);

        var response = await owner.Http.GetAsync($"{owner.Route}/capabilities");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("isVirtualServer").GetBoolean().Should().BeFalse();
        body.GetProperty("actions").GetArrayLength().Should().Be(0);
    }
}
