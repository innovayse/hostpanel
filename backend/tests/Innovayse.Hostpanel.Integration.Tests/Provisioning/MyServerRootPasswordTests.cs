using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Provisioning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <c>POST api/me/services/{id}/server/root-password</c>: the host generates a fresh password each time, sends it to the platform and
/// answers it once with <c>Cache-Control: no-store</c>; it never reaches the activity log.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class MyServerRootPasswordTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Each reset sends the platform a new password with the service's reference, and answers exactly that one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Reset_AnswersTheFreshPasswordItSentThePlatformAsync()
    {
        var gateway = new FakeVirtualServerGateway();
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-root-ok");

        var first = await owner.Http.PostAsync($"{owner.Route}/root-password", null);
        var second = await owner.Http.PostAsync($"{owner.Route}/root-password", null);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        first.Headers.CacheControl!.NoStore.Should().BeTrue("a root password must not be kept by a cache");
        var reference = await VirtualServerTestSeeds.ReferenceOfAsync(factory, owner.ServiceId);
        var orders = gateway.Received.OfType<ChangeAccountPasswordOrder>().ToList();
        orders.Should().HaveCount(2).And.OnlyContain(o => o.ServiceId == owner.ServiceId && o.ProvisioningRef == reference);
        (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("password").GetString().Should().Be(orders[0].NewPassword);
        (await second.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("password").GetString().Should().Be(orders[1].NewPassword);
        orders[0].NewPassword.Should().HaveLength(16).And.NotBe(orders[1].NewPassword);
    }

    /// <summary>When the platform could only generate a password of its own, that is the one the client is shown.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task PasswordTheClientIsShown_IsTheOneThePlatformGeneratedAsync()
    {
        var gateway = new FakeVirtualServerGateway { GeneratedPassword = "platform-made-secret" };
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-root-generated");

        var response = await owner.Http.PostAsync($"{owner.Route}/root-password", null);

        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("password").GetString().Should().Be("platform-made-secret");
    }

    /// <summary>The activity entry names the service but holds no password.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ActivityEntry_HoldsNoPasswordAsync()
    {
        var gateway = new FakeVirtualServerGateway { GeneratedPassword = "platform-made-secret" };
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-root-audit");

        (await owner.Http.PostAsync($"{owner.Route}/root-password", null)).EnsureSuccessStatusCode();

        var sentPassword = gateway.Received.OfType<ChangeAccountPasswordOrder>().Single().NewPassword;
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var entries = await context.ActivityLogs.AsNoTracking().Where(l => l.ClientId == owner.ClientId).Select(l => l.Description).ToListAsync();
        var entry = entries.Should().ContainSingle(d => d.StartsWith("Reset the root password", StringComparison.Ordinal)).Which;
        entry.Should().Contain($"#{owner.ServiceId}").And.NotContain(sentPassword).And.NotContain("platform-made-secret");
    }

    /// <summary>
    /// A platform that answers the reset with no root password leaves nothing to show: the client gets no password, and the service drops
    /// any it held and is marked as reached only with its SSH key.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SshKeyOnlyAnswer_KeepsNoPasswordAndMarksTheServiceAsync()
    {
        var gateway = new FakeVirtualServerGateway { SshKeyOnlyAnswer = true };
        var owner = await VirtualServerTestSeeds.OwnerWithServerAsync(factory, VirtualServerTestSeeds.Host(factory, gateway), "srv-root-keyonly");

        var response = await owner.Http.PostAsync($"{owner.Route}/root-password", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("password").ValueKind.Should().Be(JsonValueKind.Null);
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var service = await context.ClientServices.AsNoTracking().SingleAsync(s => s.Id == owner.ServiceId);
        service.SshKeyOnly.Should().BeTrue();
        service.Password.Should().BeNull();
    }
}
