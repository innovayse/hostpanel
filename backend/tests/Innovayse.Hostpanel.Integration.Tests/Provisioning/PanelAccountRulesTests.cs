using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Infrastructure.Provisioning;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <see cref="PanelAccountRules"/>: the panel plugin that serves the server's module and declares the account rules capability
/// decides whether a username and a domain are accepted; any other module, and a plugin that cannot be asked, accepts them.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PanelAccountRulesTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The names the plugin answers for each outcome.</summary>
    /// <param name="username">The username.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="isNewAccount">Whether the account is still to be created.</param>
    /// <param name="code">The code expected, or <see langword="null"/> for accepted.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("siteuser1", "example.com", true, null)]
    [InlineData(RulesPanelPlugin.RefusedName, "example.com", true, HostpanelErrorCodes.PANEL_USERNAME_INVALID)]
    [InlineData("siteuser1", RulesPanelPlugin.RefusedDomain, true, HostpanelErrorCodes.PANEL_DOMAIN_INVALID)]
    [InlineData(RulesPanelPlugin.NewOnlyRefusedName, null, true, HostpanelErrorCodes.PANEL_USERNAME_INVALID)]
    [InlineData(RulesPanelPlugin.NewOnlyRefusedName, null, false, null)]
    public async Task RefusalAsync_AsksTheServingPluginAsync(string username, string? domain, bool isNewAccount, string? code)
    {
        using var harness = await PanelPluginHarness.CreateAsync(
            factory, typeof(RulesPanelPlugin), extraCapabilities: [PluginCapabilities.ProvisioningPanelAccountRules]);

        var refusal = await Rules(harness).RefusalAsync(new PanelAccountNamesToCheck(harness.Module, username, domain, isNewAccount), CancellationToken.None);

        refusal.Should().Be(code);
    }

    /// <summary>A plugin without the capability is never asked, so every name is accepted.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefusalAsync_PluginWithoutTheCapability_AcceptsAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakePanelPlugin));

        var refusal = await Rules(harness).RefusalAsync(new PanelAccountNamesToCheck(harness.Module, "Any_Name!", "not a domain", true), CancellationToken.None);

        refusal.Should().BeNull();
    }

    /// <summary>A module no plugin serves accepts every name.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefusalAsync_UnservedModule_AcceptsAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(
            factory, typeof(RulesPanelPlugin), extraCapabilities: [PluginCapabilities.ProvisioningPanelAccountRules]);

        var refusal = await Rules(harness).RefusalAsync(new PanelAccountNamesToCheck("unknown-panel", RulesPanelPlugin.RefusedName, null, true), CancellationToken.None);

        refusal.Should().BeNull();
    }

    /// <summary>A plugin that is off or throws accepts the names: the provisioning call stays the authority.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefusalAsync_PluginThatCannotAnswer_AcceptsAsync()
    {
        using var off = await PanelPluginHarness.CreateAsync(
            factory, typeof(RulesPanelPlugin), enabled: false, extraCapabilities: [PluginCapabilities.ProvisioningPanelAccountRules]);
        using var throwing = await PanelPluginHarness.CreateAsync(
            factory, typeof(RulesPanelPlugin), extraCapabilities: [PluginCapabilities.ProvisioningPanelAccountRules]);

        (await Rules(off).RefusalAsync(new PanelAccountNamesToCheck(off.Module, RulesPanelPlugin.RefusedName, null, true), CancellationToken.None)).Should().BeNull();
        (await Rules(throwing).RefusalAsync(new PanelAccountNamesToCheck(throwing.Module, RulesPanelPlugin.ThrowingName, null, true), CancellationToken.None)).Should().BeNull();
    }

    /// <summary>Nothing to check is accepted without asking.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefusalAsync_NoNames_AcceptsAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(
            factory, typeof(RulesPanelPlugin), extraCapabilities: [PluginCapabilities.ProvisioningPanelAccountRules]);

        (await Rules(harness).RefusalAsync(new PanelAccountNamesToCheck(harness.Module, " ", null, true), CancellationToken.None)).Should().BeNull();
    }

    /// <summary>Builds the rules on the harness's resolver and caller.</summary>
    /// <param name="harness">The harness.</param>
    /// <returns>The rules.</returns>
    private static PanelAccountRules Rules(PanelPluginHarness harness)
    {
        return new PanelAccountRules(harness.Resolver, harness.Caller, NullLogger<PanelAccountRules>.Instance);
    }

    /// <summary>A panel plugin with fixed account name rules, keyed on the names themselves.</summary>
    public sealed class RulesPanelPlugin : FakeLoginlessPanelPlugin, IProvisioningPanelAccountRulesPlugin
    {
        /// <summary>A username the panel never takes.</summary>
        public const string RefusedName = "refused";

        /// <summary>A username the panel takes only for an existing account.</summary>
        public const string NewOnlyRefusedName = "Legacy_User";

        /// <summary>A username that makes the plugin throw.</summary>
        public const string ThrowingName = "throws";

        /// <summary>A domain the panel never takes.</summary>
        public const string RefusedDomain = "refused.invalid";

        /// <summary>Initializes the plugin the way the activator does.</summary>
        /// <param name="configuration">The plugin's own configuration.</param>
        /// <param name="transport">The host's transport.</param>
        public RulesPanelPlugin(IConfiguration configuration, IPanelTransport transport)
            : base(configuration, transport)
        {
        }

        /// <inheritdoc/>
        public Task<PanelAccountNamesCheck> CheckAccountNamesAsync(PanelAccountNamesContext context, CancellationToken ct)
        {
            if (context.Username == ThrowingName)
            {
                throw new InvalidOperationException("secret panel text");
            }

            var usernameAccepted = context.Username switch
            {
                RefusedName => false,
                NewOnlyRefusedName => context.Use == PanelAccountNameUse.ExistingAccount,
                _ => true,
            };
            return Task.FromResult(new PanelAccountNamesCheck(usernameAccepted, context.DomainName != RefusedDomain));
        }
    }
}
