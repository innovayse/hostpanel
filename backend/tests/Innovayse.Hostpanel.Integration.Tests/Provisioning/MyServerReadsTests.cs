using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain.Provisioning;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <c>GET api/me/services/{id}/server/usage</c> and <c>.../images</c>: the wire shapes the portal reads, bytes and nulls as the platform
/// gave them, asked of the platform with the service's own reference.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class MyServerReadsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The reading is answered with every figure under the name the portal reads, the state as a word and the moment as ISO 8601.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Usage_IsAnsweredInTheShapeThePortalReadsAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-usage-ok");

        var response = await owner.Http.GetAsync($"{owner.Route}/usage");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("state").GetString().Should().Be("Running");
        body.GetProperty("cpuPercent").GetDouble().Should().Be(12.5);
        body.GetProperty("memoryUsedBytes").GetInt64().Should().Be(1024);
        body.GetProperty("memoryLimitBytes").GetInt64().Should().Be(2048);
        body.GetProperty("diskUsedBytes").GetInt64().Should().Be(10);
        body.GetProperty("diskLimitBytes").GetInt64().Should().Be(100);
        body.GetProperty("bandwidthUsedBytes").GetInt64().Should().Be(5);
        body.GetProperty("bandwidthLimitBytes").GetInt64().Should().Be(500);
        body.GetProperty("readAt").GetDateTimeOffset().Should().Be(TestMoments.Seeded);
        var reference = await VirtualServerTestSeeds.ReferenceOfAsync(factory, owner.ServiceId);
        gateway.Received.Should().ContainSingle().Which.Should().Be(new VirtualServerOrder(owner.ServiceId, reference));
    }

    /// <summary>A figure the platform does not report is answered as <c>null</c>, and so is a state it does not report.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Usage_FiguresTheplatformDoesNotReport_AreNullAsync()
    {
        var gateway = new FakeVirtualServerGateway
        {
            Usage = new VirtualServerUsageDto(null, null, null, null, null, null, null, null, TestMoments.Seeded),
        };
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-usage-null");

        var body = await (await owner.Http.GetAsync($"{owner.Route}/usage")).Content.ReadFromJsonAsync<JsonElement>();

        foreach (var name in new[] { "state", "cpuPercent", "memoryUsedBytes", "memoryLimitBytes", "diskUsedBytes", "diskLimitBytes", "bandwidthUsedBytes", "bandwidthLimitBytes" })
        {
            body.GetProperty(name).ValueKind.Should().Be(JsonValueKind.Null, name);
        }
    }

    /// <summary>The images are answered as a list of id and name.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Images_AreAnsweredAsIdAndNameAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-images-ok");

        var response = await owner.Http.GetAsync($"{owner.Route}/images");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.EnumerateArray().Select(i => (i.GetProperty("id").GetString(), i.GetProperty("name").GetString()))
            .Should().Equal(("img-ubuntu", "Ubuntu 24.04"), ("img-debian", "Debian 12"));
    }
}
