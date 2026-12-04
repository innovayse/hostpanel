using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <c>GET api/admin/servers/{id}/virtual-server/plans</c>, <c>/images</c>, <c>/locations</c> and <c>/remote-servers</c>: what an admin builds a product from
/// and reconciles a platform with. Staff only, a server no virtual server plugin serves is refused, a platform that cannot do the read
/// answers its not supported code, a failing platform answers a generic failure with none of its text, and the comparison of the
/// platform's servers with the host's services marks each linked, unlinked or missing and writes nothing.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class AdminVirtualServerReadsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The four reads, by the segment that follows the server's route.</summary>
    public static TheoryData<string> Reads => new() { "plans", "images", "locations", "remote-servers" };

    /// <summary>The plans the platform lists are answered with their sizes.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Plans_AdminGetsWhatThePlatformListsAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var (http, serverId) = await AdminOnServerAsync(gateway, "adm-plans");

        var response = await http.GetAsync($"/api/admin/servers/{serverId}/virtual-server/plans");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var plans = await response.Content.ReadFromJsonAsync<JsonElement>();
        plans.EnumerateArray().Select(p => p.GetProperty("name").GetString()).Should().Equal("Small", "Large");
        plans[0].GetProperty("cpuCores").GetInt32().Should().Be(1);
        plans[1].GetProperty("cpuCores").ValueKind.Should().Be(JsonValueKind.Null);
    }

    /// <summary>The locations the platform lists are answered with their country, city and plans.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Locations_AdminGetsWhatThePlatformListsAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var (http, serverId) = await AdminOnServerAsync(gateway, "adm-locations");

        var response = await http.GetAsync($"/api/admin/servers/{serverId}/virtual-server/locations");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var locations = await response.Content.ReadFromJsonAsync<JsonElement>();
        locations.EnumerateArray().Select(l => l.GetProperty("id").GetString()).Should().Equal("eu-1", "us-1");
        locations[0].GetProperty("countryCode").GetString().Should().Be("DE");
        locations[0].GetProperty("availablePlans").EnumerateArray().Select(p => p.GetString()).Should().Equal("Small");
        locations[1].GetProperty("availablePlans").ValueKind.Should().Be(JsonValueKind.Null);
    }

    /// <summary>The images the platform lists are answered with their ids and names.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Images_AdminGetsWhatThePlatformListsAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var (http, serverId) = await AdminOnServerAsync(gateway, "adm-images");

        var response = await http.GetAsync($"/api/admin/servers/{serverId}/virtual-server/images");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var images = await response.Content.ReadFromJsonAsync<JsonElement>();
        images.EnumerateArray().Select(i => (i.GetProperty("id").GetString(), i.GetProperty("name").GetString()))
            .Should().Equal(("img-ubuntu", "Ubuntu 24.04"), ("img-debian", "Debian 12"));
    }

    /// <summary>A client, and a caller with no session, never reach a platform read.</summary>
    /// <param name="read">The read.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(Reads))]
    public async Task Read_NotStaff_IsRefusedAndThePlatformIsNotAskedAsync(string read)
    {
        var gateway = new FakeVirtualServerGateway();
        var (_, serverId) = await AdminOnServerAsync(gateway, $"adm-denied-{read}");
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var client = await VirtualServerTestSeeds.StrangerAsync(factory, host, $"adm-denied-{read}");
        var anonymous = host.Web.CreateClient();

        (await client.GetAsync($"/api/admin/servers/{serverId}/virtual-server/{read}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await anonymous.GetAsync($"/api/admin/servers/{serverId}/virtual-server/{read}")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        gateway.Received.Should().BeEmpty();
    }

    /// <summary>A server whose module no virtual server plugin serves is refused before any platform is asked.</summary>
    /// <param name="read">The read.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(Reads))]
    public async Task Read_ServerOfAnotherKind_IsRefusedAsync(string read)
    {
        var gateway = new FakeVirtualServerGateway();
        var (http, serverId) = await AdminOnServerAsync(gateway, $"adm-panel-{read}", module: TestPanelModules.Primary);

        var response = await http.GetAsync($"/api/admin/servers/{serverId}/virtual-server/{read}");

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVER_NOT_VIRTUAL_SERVER);
        gateway.Received.Should().BeEmpty();
    }

    /// <summary>An id no server takes is a 404 and a non-positive id fails validation.</summary>
    /// <param name="read">The read.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(Reads))]
    public async Task Read_UnknownOrInvalidServer_IsRefusedAsync(string read)
    {
        var (http, _) = await AdminOnServerAsync(new FakeVirtualServerGateway(), $"adm-unknown-{read}");

        var unknown = await http.GetAsync($"/api/admin/servers/{int.MaxValue}/virtual-server/{read}");
        var invalid = await http.GetAsync($"/api/admin/servers/0/virtual-server/{read}");

        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ProvisioningTestSeeds.CodeOfAsync(unknown)).Should().Be(HostpanelErrorCodes.SERVER_NOT_FOUND);
        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    /// <summary>A platform that cannot do the read answers 409 with the not supported code, so the screen asks by hand or hides the tab.</summary>
    /// <param name="read">The read.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(Reads))]
    public async Task Read_PlatformCannotDoIt_Answers409NotSupportedAsync(string read)
    {
        var gateway = new FakeVirtualServerGateway
        {
            FailWith = new DomainRuleException(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The platform cannot do it."),
        };
        var (http, serverId) = await AdminOnServerAsync(gateway, $"adm-notsupported-{read}");

        var response = await http.GetAsync($"/api/admin/servers/{serverId}/virtual-server/{read}");

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
    }

    /// <summary>A platform that fails answers 502 with the generic code and none of its own text.</summary>
    /// <param name="read">The read.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [MemberData(nameof(Reads))]
    public async Task Read_PlatformFails_Answers502WithoutItsTextAsync(string read)
    {
        var gateway = new FakeVirtualServerGateway { FailWith = new InvalidOperationException("platform secret detail") };
        var (http, serverId) = await AdminOnServerAsync(gateway, $"adm-failing-{read}");

        var response = await http.GetAsync($"/api/admin/servers/{serverId}/virtual-server/{read}");

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("platform secret detail");
    }

    /// <summary>
    /// The comparison marks a listed server a live service points at as linked to that service, a listed server none points at as unlinked,
    /// and a live service whose server is not listed as missing; a terminated service and a service of another server take no part.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Reconciliation_MarksLinkedUnlinkedAndMissingServicesAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var (http, serverId) = await AdminOnServerAsync(gateway, "adm-reconcile");
        var owner = await DomainsTestSeeds.RegisterOwnerAsync(factory, "adm-reconcile-owner");
        var linked = await SshTestSeeds.SeedServiceAsync(factory, owner.ClientId, serverId, "vm-linked");
        var missing = await SshTestSeeds.SeedServiceAsync(factory, owner.ClientId, serverId, "vm-missing");
        var terminated = await SshTestSeeds.SeedServiceAsync(factory, owner.ClientId, serverId, "vm-terminated");
        await SshTestSeeds.ChangeServiceQuietlyAsync(factory, terminated, s => s.Terminate(TestMoments.Seeded, hostingAlreadyUpdated: true));
        var otherServerId = (await AdminOnServerAsync(new FakeVirtualServerGateway(), "adm-reconcile-other")).ServerId;
        await SshTestSeeds.SeedServiceAsync(factory, owner.ClientId, otherServerId, "vm-elsewhere");
        gateway.RemoteServers =
        [
            new VirtualServerRemoteDto("vm-linked", "web-1", HostedAccountStatus.Active, "Small"),
            new VirtualServerRemoteDto("vm-stray", "stray", HostedAccountStatus.Suspended, null),
            new VirtualServerRemoteDto("vm-terminated", "old", HostedAccountStatus.Active, "Small"),
        ];

        var response = await http.GetAsync($"/api/admin/servers/{serverId}/virtual-server/remote-servers");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var rows = (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
        rows.Select(r => (r.GetProperty("state").GetString(), r.GetProperty("provisioningRef").GetString())).Should().Equal(
            ("Linked", "vm-linked"), ("Unlinked", "vm-stray"), ("Unlinked", "vm-terminated"), ("ServiceMissing", "vm-missing"));
        rows[0].GetProperty("serviceId").GetInt32().Should().Be(linked);
        rows[0].GetProperty("name").GetString().Should().Be("web-1");
        rows[0].GetProperty("plan").GetString().Should().Be("Small");
        rows[1].GetProperty("serviceId").ValueKind.Should().Be(JsonValueKind.Null);
        rows[3].GetProperty("serviceId").GetInt32().Should().Be(missing);
        rows[3].GetProperty("name").ValueKind.Should().Be(JsonValueKind.Null);
        rows[3].GetProperty("status").ValueKind.Should().Be(JsonValueKind.Null);
    }

    /// <summary>The comparison writes nothing: the services are the same before and after it, and the platform is only asked to list.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Reconciliation_ChangesNothingAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var (http, serverId) = await AdminOnServerAsync(gateway, "adm-readonly");
        var owner = await DomainsTestSeeds.RegisterOwnerAsync(factory, "adm-readonly-owner");
        var serviceId = await SshTestSeeds.SeedServiceAsync(factory, owner.ClientId, serverId, "vm-readonly");
        gateway.RemoteServers = [new VirtualServerRemoteDto("vm-stray", "stray", HostedAccountStatus.Active, null)];

        (await http.GetAsync($"/api/admin/servers/{serverId}/virtual-server/remote-servers")).EnsureSuccessStatusCode();

        gateway.Received.Should().ContainSingle().Which.Should().Be("ListServersAsync");
        (await VirtualServerTestSeeds.ReferenceOfAsync(factory, serviceId)).Should().Be("vm-readonly");
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        context.ClientServices.Where(s => s.ServerId == serverId).Select(s => s.Status).ToList().Should().OnlyContain(s => s == ServiceStatus.Active);
    }

    /// <summary>Seeds a server of a module and gives an admin of the derived host, which resolves the server to the gateway.</summary>
    /// <param name="gateway">The gateway the server resolves to.</param>
    /// <param name="label">A label folded into the server name, for readable failures.</param>
    /// <param name="module">The server's module; by default one a virtual server plugin serves.</param>
    /// <returns>The admin's client and the server's id.</returns>
    private async Task<(HttpClient Http, int ServerId)> AdminOnServerAsync(
        FakeVirtualServerGateway gateway, string label, string module = FakeVirtualServerModules.Plain)
    {
        var host = VirtualServerTestSeeds.Host(factory, gateway);
        var http = host.Web.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await factory.GetAdminTokenAsync());

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var server = await ServersTestSeeds.AddServerAsync(context, $"{label}-{Guid.NewGuid():N}", "vps.example.test", module);
        FakeVirtualServerGatewayFactory.Register(server.Name, gateway);
        return (http, server.Id);
    }
}
