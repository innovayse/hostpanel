using System.Net;
using Innovayse.Hostpanel.Infrastructure.Security;
using Innovayse.Hostpanel.Infrastructure.Security.Extensions;
using Innovayse.Hostpanel.Infrastructure.Security.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Security;

/// <summary>
/// Tests whether a client registered with <see cref="OutboundHttpClientBuilderExtensions.AddOutboundAddressGuard"/> follows a
/// redirect: with <c>followRedirects: false</c> it must not, because a panel request can carry a password and a token, and a 307
/// or 308 would resend both to another host.
/// </summary>
public sealed class OutboundAddressGuardRedirectTests
{
    /// <summary>The name the stub servers are reached by; the panel route sends it to loopback.</summary>
    private const string PanelHost = "panel.invalid";

    /// <summary>The name the guarded client is registered under.</summary>
    private const string ClientName = "guarded";

    /// <summary>A reply that reports success, served by the second location.</summary>
    private const string Ok = """{"ok":true}""";

    /// <summary>With redirects off, a 307 is answered as it is and the second location receives nothing.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Call_TemporaryRedirect_WhenNotFollowedLeavesTheOtherLocationUntouchedAsync()
    {
        await using var panel = await StubHttpServer.StartAsync();
        await using var other = await StubHttpServer.StartAsync();
        panel.Enqueue(RedirectTo(other));
        other.Enqueue(Ok);
        await using var provider = BuildProvider(followRedirects: false);
        using var http = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName);

        using var response = await http.PostAsync(
            $"http://{PanelHost}:{panel.BaseAddress.Port}/api/password", new StringContent("password=x"));

        response.StatusCode.Should().Be(HttpStatusCode.TemporaryRedirect);
        panel.Requests.Should().ContainSingle();
        other.Requests.Should().BeEmpty();
    }

    /// <summary>With redirects left on, the same 307 does reach the second location, so the test above proves the option.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Call_TemporaryRedirect_WhenFollowedReachesTheOtherLocationAsync()
    {
        await using var panel = await StubHttpServer.StartAsync();
        await using var other = await StubHttpServer.StartAsync();
        panel.Enqueue(RedirectTo(other));
        other.Enqueue(Ok);
        await using var provider = BuildProvider(followRedirects: true);
        using var http = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName);

        using var response = await http.PostAsync(
            $"http://{PanelHost}:{panel.BaseAddress.Port}/api/password", new StringContent("password=x"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        other.Requests.Should().ContainSingle();
    }

    /// <summary>Builds a 307 reply that points at another stub server.</summary>
    /// <param name="target">The server the redirect points at.</param>
    /// <returns>The scripted reply.</returns>
    private static StubReply RedirectTo(StubHttpServer target) =>
        new(
            HttpStatusCode.TemporaryRedirect,
            string.Empty,
            Headers: new Dictionary<string, string> { ["Location"] = $"http://{PanelHost}:{target.BaseAddress.Port}/api/account" });

    /// <summary>
    /// Registers a guarded named client, with the panel host routed to loopback so the connector lets the stub servers be dialled.
    /// </summary>
    /// <param name="followRedirects">Whether the guarded client follows redirects.</param>
    /// <returns>The built provider.</returns>
    private static ServiceProvider BuildProvider(bool followRedirects)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new OutboundNetworkOptions()));
        services.AddSingleton(Options.Create(new PanelNetworkOptions { HostAddresses = $"{PanelHost}=127.0.0.1" }));
        services.AddSingleton<OutboundConnector>();
        services.AddHttpClient(ClientName).AddOutboundAddressGuard(followRedirects);
        return services.BuildServiceProvider();
    }
}
