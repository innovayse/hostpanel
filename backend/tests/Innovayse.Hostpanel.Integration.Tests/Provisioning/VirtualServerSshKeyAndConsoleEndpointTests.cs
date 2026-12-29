using System.Reflection;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Notifications.Common.TemplateModels;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
using Innovayse.Hostpanel.Infrastructure.Provisioning;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// The two answers of a virtual server plugin that carry a credential in a new shape, against the real gateway and a fake plugin built
/// by the real activator. A server with no root password (<c>SshKeyOnly</c>) is created with the SSH key the host sends, answers no
/// password and never has one stored; a console in endpoint form (a host, a port and a password) is checked by the host before it
/// is answered, and neither the password nor the host reaches a log or a printed value. A platform that needs a key is never sent
/// a create without one, and the service-ready e-mail never carries a password.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class VirtualServerSshKeyAndConsoleEndpointTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The service every console test acts on.</summary>
    private const int ServiceId = 7;

    /// <summary>The platform's reference for the server every console test acts on.</summary>
    private const string ProvisioningRef = "vm-7";

    /// <summary>The password of a console endpoint, which must reach no log.</summary>
    private const string ConsolePassword = "vnc-console-secret-9";

    /// <summary>A real ED25519 public key in its canonical form.</summary>
    private const string Key = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIG6EJIHRxsxge2aZnl+clPBfoX0nmvD7FfHXM2QQ3+3b";

    /// <summary>A create answered "no root password" is a created server with the flag and no password, and the plugin was handed the key.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_SshKeyOnly_AnswersTheFlagAndNoPasswordAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Create = ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(
            new VirtualServerInstance("vm-key", "203.0.113.50", null, null) { SshKeyOnly = true });

        var result = await harness.Gateway().ProvisionAsync(Order(Key), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.Created);
        result.SshKeyOnly.Should().BeTrue();
        result.AssignedPassword.Should().BeNull();
        harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<VirtualServerCreateContext>()
            .Which.SshPublicKey.Should().Be(Key);
    }

    /// <summary>A password a plugin wrongly sends next to the flag is dropped by the host and never reaches the result.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_SshKeyOnly_DropsAPasswordSentNextToTheFlagAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Create = ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(
            new VirtualServerInstance("vm-key", "203.0.113.50", null, "should-not-be-kept") { SshKeyOnly = true });

        var result = await harness.Gateway().ProvisionAsync(Order(Key), CancellationToken.None);

        result.SshKeyOnly.Should().BeTrue();
        result.AssignedPassword.Should().BeNull();
        result.ToString().Should().NotContain("should-not-be-kept");
    }

    /// <summary>A repeated create that finds the key-only server again answers the flag too, so the retry stores no password either.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_SshKeyOnly_AlreadyApplied_AnswersTheFlagAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Create = ValueResult<VirtualServerInstance, PanelRefusalReason>.AlreadyDone(
            new VirtualServerInstance("vm-key", null, null, null) { SshKeyOnly = true });

        var result = await harness.Gateway().ProvisionAsync(Order(Key), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.AlreadyExists);
        result.SshKeyOnly.Should().BeTrue();
        result.AssignedPassword.Should().BeNull();
    }

    /// <summary>A server that does have a root password is not marked, so a plugin that says nothing keeps today's meaning.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_WithoutTheFlag_IsNotMarkedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Create = ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(
            new VirtualServerInstance("vm-pw", "203.0.113.50", null, "platform-pw"));

        var result = await harness.Gateway().ProvisionAsync(Order(null), CancellationToken.None);

        result.SshKeyOnly.Should().BeFalse();
        result.AssignedPassword.Should().Be("platform-pw");
    }

    /// <summary>A platform that declares it needs a key is never sent a create without one: the router refuses and the plugin is not called.</summary>
    /// <param name="key">The key the order carries.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Router_SshKeyRequired_RefusesACreateWithoutAKeyAsync(string? key)
    {
        using var harness = await PanelPluginHarness.CreateAsync(
            factory, typeof(FakeVirtualServerPlugin), serverModule: null, extraCapabilities: PluginCapabilities.VirtualServerSshKeyRequired);
        var router = harness.Router();

        router.RequiresSshKey(harness.Connection).Should().BeTrue();
        var act = () => router.ProvisionAsync(harness.Connection, RouterOrder(key), null, null, CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PRODUCT_SSH_KEY_REQUIRED);
        harness.VirtualServerScript.Received.Should().BeEmpty();
    }

    /// <summary>A platform that declares it needs a key is sent the create with the key.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Router_SshKeyRequired_SendsTheKeyAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(
            factory, typeof(FakeVirtualServerPlugin), serverModule: null, extraCapabilities: PluginCapabilities.VirtualServerSshKeyRequired);

        await harness.Router().ProvisionAsync(harness.Connection, RouterOrder(Key), null, null, CancellationToken.None);

        harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<VirtualServerCreateContext>()
            .Which.SshPublicKey.Should().Be(Key);
    }

    /// <summary>A platform that does not declare the capability needs no key, and a key given is still passed on.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Router_WithoutTheCapability_NeedsNoKeyAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var router = harness.Router();

        router.RequiresSshKey(harness.Connection).Should().BeFalse();
        await router.ProvisionAsync(harness.Connection, RouterOrder(null), null, null, CancellationToken.None);
        await router.ProvisionAsync(harness.Connection, RouterOrder(Key), null, null, CancellationToken.None);

        harness.VirtualServerScript.Received.OfType<VirtualServerCreateContext>().Select(c => c.SshPublicKey)
            .Should().Equal(null, Key);
    }

    /// <summary>A console in endpoint form is answered as protocol, host, port and password with an empty address, and prints its password masked.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Console_Endpoint_IsAnsweredAsHostPortAndPasswordAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(
            factory, typeof(FakeVirtualServerPlugin), serverModule: null, extraCapabilities: PluginCapabilities.VirtualServerConsole);
        var expiresAt = TestMoments.Present().AddMinutes(5);
        harness.VirtualServerScript.Console = ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
            VirtualServerConsole.FromEndpoint(
                new VirtualServerConsoleEndpoint(VirtualServerConsoleProtocol.Vnc, "console.example.test", 5901, ConsolePassword), expiresAt));

        var answer = await harness.Gateway().CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        answer.Url.Should().BeEmpty();
        answer.ExpiresAt.Should().Be(expiresAt);
        answer.Endpoint.Should().NotBeNull();
        answer.Endpoint!.Protocol.ToString().Should().Be("Vnc");
        answer.Endpoint.Host.Should().Be("console.example.test");
        answer.Endpoint.Port.Should().Be(5901);
        answer.Endpoint.Password.Should().Be(ConsolePassword);
        answer.ToString().Should().NotContain(ConsolePassword);
        answer.Endpoint.ToString().Should().NotContain(ConsolePassword);
    }

    /// <summary>A console with no password is answered with none, and each protocol keeps its own name.</summary>
    /// <param name="protocol">The SDK's protocol.</param>
    /// <param name="expected">The name the host answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "Vnc")]
    [InlineData(VirtualServerConsoleProtocol.Serial, "Serial")]
    [InlineData(VirtualServerConsoleProtocol.Web, "Web")]
    public async Task Console_Endpoint_WithoutAPassword_KeepsItsProtocolAsync(VirtualServerConsoleProtocol protocol, string expected)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Console = ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
            VirtualServerConsole.FromEndpoint(
                new VirtualServerConsoleEndpoint(protocol, "203.0.113.9", 2222, null), TestMoments.Present().AddMinutes(5)));

        var answer = await harness.Gateway().CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        answer.Endpoint!.Protocol.ToString().Should().Be(expected);
        answer.Endpoint.Password.Should().BeNull();
    }

    /// <summary>A console that offers both forms answers both.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Console_AddressAndEndpoint_AreBothAnsweredAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Console = ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
            new VirtualServerConsole("https://console.example.test/session/abc", TestMoments.Present().AddMinutes(5))
            {
                Endpoint = new VirtualServerConsoleEndpoint(VirtualServerConsoleProtocol.Web, "console.example.test", 443, null),
            });

        var answer = await harness.Gateway().CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        answer.Url.Should().Be("https://console.example.test/session/abc");
        answer.Endpoint.Should().NotBeNull();
    }

    /// <summary>
    /// An endpoint the host will not hand on is refused whatever the plugin says, as an upstream failure: an unknown protocol, a host
    /// that is not a bare name or address, a port out of range, a password with a line break, no expiry, an expiry in the past or one
    /// beyond the cap.
    /// </summary>
    /// <param name="protocol">The protocol the plugin answers.</param>
    /// <param name="host">The host the plugin answers.</param>
    /// <param name="port">The port the plugin answers.</param>
    /// <param name="password">The password the plugin answers.</param>
    /// <param name="minutes">Minutes from now the plugin says it expires, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(VirtualServerConsoleProtocol.Unknown, "console.example.test", 5901, "pw", 5)]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "", 5901, "pw", 5)]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "https://console.example.test", 5901, "pw", 5)]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "user@console.example.test", 5901, "pw", 5)]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "console.example.test/path", 5901, "pw", 5)]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "console example", 5901, "pw", 5)]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "console.example.test", 0, "pw", 5)]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "console.example.test", 65536, "pw", 5)]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "console.example.test", 5901, "line\nbreak", 5)]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "console.example.test", 5901, "pw", null)]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "console.example.test", 5901, "pw", -1)]
    [InlineData(VirtualServerConsoleProtocol.Vnc, "console.example.test", 5901, "pw", 120)]
    public async Task Console_UnacceptableEndpoint_IsRefusedAsAnUpstreamFailureAsync(
        VirtualServerConsoleProtocol protocol, string host, int port, string password, int? minutes)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Console = ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
            VirtualServerConsole.FromEndpoint(
                new VirtualServerConsoleEndpoint(protocol, host, port, password), minutes is { } m ? TestMoments.Present().AddMinutes(m) : null));

        var act = () => harness.Gateway().CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
    }

    /// <summary>A console with neither an address nor an endpoint is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Console_WithNeitherForm_IsRefusedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Console = ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
            new VirtualServerConsole(string.Empty, TestMoments.Present().AddMinutes(5)));

        var act = () => harness.Gateway().CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
    }

    /// <summary>
    /// Nothing of an endpoint reaches the log, accepted or refused: not its password and not its host, so a log shipped to a third party
    /// never holds a credential.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Console_Endpoint_NeverReachesTheLogAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var log = new CapturingLogger<PanelPluginVirtualServerGateway>();
        var gateway = harness.Gateway(log);
        harness.VirtualServerScript.Console = ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
            VirtualServerConsole.FromEndpoint(
                new VirtualServerConsoleEndpoint(VirtualServerConsoleProtocol.Vnc, "console.example.test", 5901, ConsolePassword),
                TestMoments.Present().AddMinutes(5)));
        await gateway.CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);
        harness.VirtualServerScript.Console = ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
            VirtualServerConsole.FromEndpoint(
                new VirtualServerConsoleEndpoint(VirtualServerConsoleProtocol.Vnc, "refused-host.example.test", 0, ConsolePassword),
                TestMoments.Present().AddMinutes(5)));
        var refused = () => gateway.CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);
        await refused.Should().ThrowAsync<DomainRuleException>();

        log.Messages.Should().NotBeEmpty("the refused endpoint is logged, without its details");
        // The generated plugin id is random hex, so it can hold the port's digits by chance: it is taken out before the check.
        string.Join(Environment.NewLine, log.Messages).Replace(harness.PluginId, string.Empty, StringComparison.Ordinal).Should()
            .NotContain(ConsolePassword).And.NotContain("console.example.test").And.NotContain("refused-host").And.NotContain("5901");
    }

    /// <summary>The key a create sends and the password of a create reach no log.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_SshKeyOnly_NeverLogsAPasswordAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var log = new CapturingLogger<PanelPluginVirtualServerGateway>();
        harness.VirtualServerScript.Create = ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(
            new VirtualServerInstance("vm-key", "203.0.113.50", null, "leaked-generated-pw") { SshKeyOnly = true });

        await harness.Gateway(log).ProvisionAsync(Order(Key), CancellationToken.None);

        string.Join(Environment.NewLine, log.Messages).Should().NotContain("pw-secret-1").And.NotContain("leaked-generated-pw");
    }

    /// <summary>The data the service-ready e-mail is rendered from has no password to print, so no template can show one.</summary>
    [Fact]
    public void ServiceProvisionedEmail_CarriesNoPassword()
    {
        var members = typeof(ProvisionedServiceTemplateData).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name);

        members.Should().NotContain(name => name.Contains("Password", StringComparison.OrdinalIgnoreCase)
            || name.Contains("Secret", StringComparison.OrdinalIgnoreCase));
        typeof(ServiceProvisionedTemplateModel).GetProperties(BindingFlags.Public | BindingFlags.Instance).Select(p => p.Name)
            .Should().NotContain(name => name.Contains("Password", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Builds the order every gateway create test sends.</summary>
    /// <param name="key">The SSH public key the order carries, or <see langword="null"/> for none.</param>
    /// <returns>An order for service 7 on a plan named <c>small</c>.</returns>
    private static VirtualServerProvisionOrder Order(string? key)
    {
        return new VirtualServerProvisionOrder(
            7, "vps1.example.com", "small", VirtualServerProvisionOrder.NoImage, "pw-secret-1", 3, "owner@example.test", "Olga Owner")
        {
            SshPublicKey = key,
        };
    }

    /// <summary>Builds the order every router create test sends.</summary>
    /// <param name="key">The SSH public key the order carries, or <see langword="null"/> for none.</param>
    /// <returns>An order for service 7 on a plan named <c>Small</c>.</returns>
    private static ProvisionAccountOrder RouterOrder(string? key)
    {
        return new ProvisionAccountOrder(7, "vps1.example.com", "alice", "pw-secret-1", "Small", 3, "owner@example.test", "Olga Owner")
        {
            SshPublicKey = key,
        };
    }
}
