using System.Net;
using System.Net.Http.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Constants;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// What every route of <c>api/me/services/{id}/server</c> shares, proven over HTTP against the real handler chain and a scripted
/// gateway: the caller must be signed in and must own the service, the service must be an Active virtual server, and what the platform
/// refuses with reaches the caller as its own code while any other failure is a generic one that carries none of the platform's text.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class MyServerRoutesTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The routes that change or read the server, each as a request for a route prefix; every route of the controller but the capabilities one.</summary>
    private static readonly IReadOnlyDictionary<string, Func<HttpClient, string, Task<HttpResponseMessage>>> ActionRoutes =
        new Dictionary<string, Func<HttpClient, string, Task<HttpResponseMessage>>>
        {
            ["usage"] = (http, route) => http.GetAsync($"{route}/usage"),
            ["images"] = (http, route) => http.GetAsync($"{route}/images"),
            ["start"] = (http, route) => http.PostAsync($"{route}/start", null),
            ["stop"] = (http, route) => http.PostAsync($"{route}/stop", null),
            ["reboot"] = (http, route) => http.PostAsync($"{route}/reboot", null),
            ["force-power-off"] = (http, route) => http.PostAsync($"{route}/force-power-off", null),
            ["rebuild"] = (http, route) => http.PostAsJsonAsync($"{route}/rebuild", new { imageId = "img-debian" }),
            ["root-password"] = (http, route) => http.PostAsync($"{route}/root-password", null),
            ["console"] = (http, route) => http.PostAsync($"{route}/console", null),
        };

    /// <summary>Every route name, the capabilities route included.</summary>
    public static TheoryData<string> AllRoutes { get; } = ["capabilities", .. ActionRoutes.Keys];

    /// <summary>Every route name but the capabilities route, which answers an ordinary "nothing to offer" instead of a refusal.</summary>
    public static TheoryData<string> RefusingRoutes { get; } = [.. ActionRoutes.Keys];

    /// <summary>Sends the request of a route by name.</summary>
    /// <param name="http">The client to send it with.</param>
    /// <param name="route">The route name.</param>
    /// <param name="prefix">The service's server route prefix, <c>/api/me/services/{id}/server</c>.</param>
    /// <returns>The response.</returns>
    public static Task<HttpResponseMessage> SendAsync(HttpClient http, string route, string prefix)
    {
        return route is "capabilities" ? http.GetAsync($"{prefix}/capabilities") : ActionRoutes[route](http, prefix);
    }

    /// <summary>A request without a session is refused before anything else.</summary>
    /// <param name="route">The route name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(AllRoutes))]
    public async Task EveryRoute_WithoutASession_Returns401Async(string route)
    {
        var response = await SendAsync(factory.CreateClient(), route, $"/api/me/services/{ProvisioningTestSeeds.NoSuchServiceId}/server");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>A service that belongs to somebody else answers 404 <c>SERVICE_NOT_FOUND</c> and the platform is never asked.</summary>
    /// <param name="route">The route name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(AllRoutes))]
    public async Task EveryRoute_AStrangersService_Returns404AndThePlatformIsNeverAskedAsync(string route)
    {
        var gateway = new FakeVirtualServerGateway();
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, $"srv-owner-{route}");
        var stranger = await VirtualServerTestSeeds.StrangerAsync(factory, host, $"srv-stranger-{route}");

        var response = await SendAsync(stranger, route, owner.Route);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_NOT_FOUND);
        gateway.Received.Should().BeEmpty();
    }

    /// <summary>A service that does not exist answers exactly like one that is somebody else's.</summary>
    /// <param name="route">The route name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(AllRoutes))]
    public async Task EveryRoute_AMissingService_AnswersLikeAStrangersAsync(string route)
    {
        var host = VirtualServerTestSeeds.Host(factory, new FakeVirtualServerGateway());
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, $"srv-missing-{route}");

        var response = await SendAsync(owner.Http, route, $"/api/me/services/{ProvisioningTestSeeds.NoSuchServiceId}/server");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_NOT_FOUND);
    }

    /// <summary>A non-positive id is refused by the validator before any handler runs.</summary>
    /// <param name="route">The route name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(AllRoutes))]
    public async Task EveryRoute_ANonPositiveId_Returns400ValidationErrorAsync(string route)
    {
        var gateway = new FakeVirtualServerGateway();
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, $"srv-zero-{route}");

        var response = await SendAsync(owner.Http, route, "/api/me/services/0/server");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await DomainsTestSeeds.ReadErrorCodeAsync(response)).Should().Be(SharedErrorCodes.ValidationError);
        gateway.Received.Should().BeEmpty();
    }

    /// <summary>A suspended or terminated service is never touched by its client: 400 <c>SERVICE_NOT_ACTIVE</c>, and the platform is not asked.</summary>
    /// <param name="route">The route name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(RefusingRoutes))]
    public async Task EveryRoute_AServiceThatIsNotActive_IsRefusedAsync(string route)
    {
        foreach (var status in new[] { ServiceStatus.Suspended, ServiceStatus.Terminated })
        {
            var gateway = new FakeVirtualServerGateway();
            var host = VirtualServerTestSeeds.Host(factory, gateway);
            var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, $"srv-{status}-{route}", status: status);

            var response = await SendAsync(owner.Http, route, owner.Route);

            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, status.ToString());
            (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_NOT_ACTIVE, status.ToString());
            gateway.Received.Should().BeEmpty(status.ToString());
        }
    }

    /// <summary>A service on a server no virtual server plugin serves answers 409 <c>SERVICE_NOT_VIRTUAL_SERVER</c> and the platform is not asked.</summary>
    /// <param name="route">The route name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(RefusingRoutes))]
    public async Task EveryRoute_AServiceThatIsNotAVirtualServer_Returns409Async(string route)
    {
        var gateway = new FakeVirtualServerGateway();
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, $"srv-hosting-{route}", TestPanelModules.Primary);

        var response = await SendAsync(owner.Http, route, owner.Route);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_NOT_VIRTUAL_SERVER);
        gateway.Received.Should().BeEmpty();
    }

    /// <summary>A service with no usable server answers 400 <c>SERVICE_NO_SERVER_ASSIGNED</c>.</summary>
    /// <param name="route">The route name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(RefusingRoutes))]
    public async Task EveryRoute_AServiceWithNoServer_Returns400Async(string route)
    {
        var gateway = new FakeVirtualServerGateway();
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, host, $"srv-noserver-{route}");
        await ProvisioningTestSeeds.ClearAssignedServerAsync(factory, owner.ServiceId);

        var response = await SendAsync(owner.Http, route, owner.Route);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_NO_SERVER_ASSIGNED);
        gateway.Received.Should().BeEmpty();
    }

    /// <summary>
    /// A coded refusal of the platform reaches the caller as its own code and status (an operation it cannot do is a conflict, a
    /// refusal of the host's credentials is a bad gateway, a plugin that is off is unavailable).
    /// </summary>
    /// <param name="route">The route name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(RefusingRoutes))]
    public async Task EveryRoute_APlatformRefusal_IsAnsweredWithItsOwnCodeAsync(string route)
    {
        (string Code, HttpStatusCode Status)[] refusals =
        [
            (HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, HttpStatusCode.Conflict),
            (HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND, HttpStatusCode.Conflict),
            (HostpanelErrorCodes.PANEL_ACCESS_DENIED, HttpStatusCode.BadGateway),
            (HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE, HttpStatusCode.ServiceUnavailable),
        ];
        var gateway = new FakeVirtualServerGateway();
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var owner = await OwnerOfAServerThatOffersEveryRouteAsync(host, route, $"srv-refused-{route}");

        foreach (var (code, status) in refusals)
        {
            gateway.FailWith = new DomainRuleException(code, "the platform said no");

            var response = await SendAsync(owner.Http, route, owner.Route);

            response.StatusCode.Should().Be(status, code);
            (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(code);
        }
    }

    /// <summary>A failure that is not a coded refusal is answered with the generic code and none of what the platform said.</summary>
    /// <param name="route">The route name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(RefusingRoutes))]
    public async Task EveryRoute_AnyOtherFailure_IsGenericAndLeaksNothingAsync(string route)
    {
        var gateway = new FakeVirtualServerGateway { FailWith = new InvalidOperationException("secret-detail from api.platform.internal token=abc") };
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var owner = await OwnerOfAServerThatOffersEveryRouteAsync(host, route, $"srv-failed-{route}");

        var response = await SendAsync(owner.Http, route, owner.Route);

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain("secret-detail").And.NotContain("api.platform.internal").And.NotContain("token=abc");
    }

    /// <summary>
    /// Seeds an owner whose server the route under test is offered for: the console route needs a plugin that declares the console,
    /// and the forced power off needs one that declares it and a product that lets the client use it (both are asked before the
    /// platform is, so a server without them refuses with <c>PANEL_OPERATION_NOT_SUPPORTED</c> and never reaches the platform).
    /// </summary>
    /// <param name="host">The host serving the scripted gateway.</param>
    /// <param name="route">The route name.</param>
    /// <param name="label">The owner's label.</param>
    /// <returns>The signed-in client, its id, the server and the service.</returns>
    private async Task<VirtualServerScenario> OwnerOfAServerThatOffersEveryRouteAsync(VirtualServerHost host, string route, string label)
    {
        var forcePowerOff = route is "force-power-off";
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(
            factory, host, label, forcePowerOff ? FakeVirtualServerModules.WithForcePowerOff : FakeVirtualServerModules.WithConsole);
        if (forcePowerOff)
        {
            await VirtualServerTestSeeds.AllowClientForcePowerOffAsync(factory, owner.ServiceId);
        }

        return owner;
    }
}
