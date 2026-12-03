using System.Net;
using System.Net.Http.Headers;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <c>POST api/provisioning/{id}/force-power-off</c>: staff cut the power of any client's virtual server without the product having to allow
/// it, only an active virtual server is acted on, the platform is asked with the service's own reference, and the client's activity log
/// records it only when it succeeded.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class AdminForcePowerOffTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>An admin forces the power off of a server whose product does not allow it to clients.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Admin_ForcesThePowerOffWithoutTheProductAllowingItAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(
            factory, VirtualServerTestSeeds.Host(factory, gateway), "adm-poweroff-ok", FakeVirtualServerModules.WithForcePowerOff);
        var admin = await AdminOfAsync(gateway);

        var response = await admin.PostAsync($"/api/provisioning/{owner.ServiceId}/force-power-off", null);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        var reference = await VirtualServerTestSeeds.ReferenceOfAsync(factory, owner.ServiceId);
        gateway.Received.Should().ContainSingle().Which.Should().Be(new VirtualServerOrder(owner.ServiceId, reference));
        (await ActivityOfAsync(owner.ClientId)).Should().ContainSingle(d => d.Contains($"#{owner.ServiceId}", StringComparison.Ordinal));
    }

    /// <summary>
    /// A plugin that does not declare the force power off is refused with 409 <c>PANEL_OPERATION_NOT_SUPPORTED</c> (not a 502) before the
    /// platform is asked, and nothing is written to the activity log.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Admin_WhenThePluginIsNotSupported_AnswersConflictAndLogsNothingAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "adm-poweroff-refused");
        var admin = await AdminOfAsync(gateway);

        var response = await admin.PostAsync($"/api/provisioning/{owner.ServiceId}/force-power-off", null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        gateway.Received.Should().BeEmpty();
        (await ActivityOfAsync(owner.ClientId)).Should().BeEmpty();
    }

    /// <summary>A declared plugin whose platform refuses answers the platform's code, and nothing is written to the activity log.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Admin_WhenThePlatformRefuses_AnswersItsCodeAndLogsNothingAsync()
    {
        var gateway = new FakeVirtualServerGateway { FailWith = new DomainRuleException("PANEL_OPERATION_NOT_SUPPORTED", "no") };
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(
            factory, VirtualServerTestSeeds.Host(factory, gateway), "adm-poweroff-platform-refused", FakeVirtualServerModules.WithForcePowerOff);
        var admin = await AdminOfAsync(gateway);

        var response = await admin.PostAsync($"/api/provisioning/{owner.ServiceId}/force-power-off", null);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ActivityOfAsync(owner.ClientId)).Should().BeEmpty();
    }

    /// <summary>A suspended service is not acted on, and the platform is not asked.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Admin_OnAServiceThatIsNotActive_IsRefusedWithoutAskingThePlatformAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(
            factory, VirtualServerTestSeeds.Host(factory, gateway), "adm-poweroff-suspended", status: ServiceStatus.Suspended);
        var admin = await AdminOfAsync(gateway);

        var response = await admin.PostAsync($"/api/provisioning/{owner.ServiceId}/force-power-off", null);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        gateway.Received.Should().BeEmpty();
    }

    /// <summary>A client is not staff: the route is refused for them.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Client_IsForbiddenAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(
            factory, VirtualServerTestSeeds.Host(factory, gateway), "adm-poweroff-client", FakeVirtualServerModules.WithForcePowerOff);

        var response = await owner.Http.PostAsync($"/api/provisioning/{owner.ServiceId}/force-power-off", null);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        gateway.Received.Should().BeEmpty();
    }

    /// <summary>Gives an admin of the derived host that resolves every virtual server to the gateway.</summary>
    /// <param name="gateway">The gateway the servers resolve to.</param>
    /// <returns>The admin's client.</returns>
    private async Task<HttpClient> AdminOfAsync(FakeVirtualServerGateway gateway)
    {
        var http = VirtualServerTestSeeds.Host(factory, gateway).Web.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await factory.GetAdminTokenAsync());
        return http;
    }

    /// <summary>Reads what the client's activity log says about their virtual server.</summary>
    /// <param name="clientId">The client.</param>
    /// <returns>The descriptions of the entries about a virtual server.</returns>
    private async Task<IReadOnlyList<string>> ActivityOfAsync(int clientId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return await context.ActivityLogs.AsNoTracking()
            .Where(l => l.ClientId == clientId && l.Description.Contains("virtual server"))
            .Select(l => l.Description)
            .ToListAsync();
    }
}
