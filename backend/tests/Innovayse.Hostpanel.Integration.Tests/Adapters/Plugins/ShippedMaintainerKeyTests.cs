using Innovayse.Hostpanel.Infrastructure.Plugins.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;

/// <summary>
/// The maintainer keys shipped in <c>appsettings.json</c> are the keys official plugins are signed with, so a stock host
/// trusts the packages the plugin registry serves without the operator adding anything. The first key signed the
/// releases up to November 2026 and stays trusted so installed plugins keep loading; the second signs every release
/// since.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host, whose options are bound from the shipped settings.</param>
public sealed class ShippedMaintainerKeyTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The shipped maintainer list holds both official keys with their public halves, and nothing else.</summary>
    [Fact]
    public void TheShippedMaintainerKeys_AreTheOfficialPluginKeys()
    {
        var options = factory.Services.GetRequiredService<IOptions<PluginSigningOptions>>().Value;

        options.MaintainerKeys.Should().BeEquivalentTo(
        [
            new TrustedPluginKey
            {
                KeyId = "official-innovayse-2026",
                PublicKey = "j2rBL9ml72UXJWaqLBK6UafGJiV3XrLz3KhM4dexSM0=",
            },
            new TrustedPluginKey
            {
                KeyId = "official-innovayse-2026c",
                PublicKey = "Fjkinq5SM8achSbMMuBkqBKLwyeaYk0rizECQM895pY=",
            },
        ]);
    }
}
