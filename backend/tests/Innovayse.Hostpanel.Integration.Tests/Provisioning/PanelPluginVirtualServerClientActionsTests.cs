using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// The client facing operations of <see cref="Innovayse.Hostpanel.Infrastructure.Provisioning.PanelPluginVirtualServerGateway"/> (power,
/// rebuild, root password, console, usage, images) against a fake virtual server plugin built by the real activator: each hands the
/// plugin the context the SDK documents, every answer the plugin can give is mapped onto the port, a console address is checked by the
/// host before it is answered, and no password or address reaches a printed value.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PanelPluginVirtualServerClientActionsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The service every test acts on.</summary>
    private const int ServiceId = 7;

    /// <summary>The platform's reference for the server every test acts on.</summary>
    private const string ProvisioningRef = "vm-7";

    /// <summary>The password the host asks the platform to set in the rebuild and reset tests.</summary>
    private const string RequestedPassword = "requested-secret-1";

    /// <summary>The three power actions reach the plugin's own operation with the service, the reference and the stored server.</summary>
    /// <param name="action">The power action.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(VirtualServerPowerAction.Start)]
    [InlineData(VirtualServerPowerAction.Stop)]
    [InlineData(VirtualServerPowerAction.Reboot)]
    public async Task Power_HandsThePluginTheServerAndTheReferenceAsync(VirtualServerPowerAction action)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        await harness.Gateway().PowerAsync(new VirtualServerPowerOrder(ServiceId, ProvisioningRef, action), CancellationToken.None);

        var context = harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<PanelAccountContext>().Which;
        context.Server.ServerId.Should().Be(harness.Server.Id);
        context.Server.Password.Should().Be(PanelPluginHarness.ServerPassword);
        context.Service.Should().Be(new PanelService(ServiceId, ProvisioningRef));
    }

    /// <summary>Each power action asks the plugin for that action only: one scripted to refuse start does not stop the stop.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Power_EachActionUsesItsOwnOperationAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Start = PanelActionResult.NotSupported();
        harness.VirtualServerScript.Reboot = PanelActionResult.Refused(PanelRefusalReason.LimitReached);
        var gateway = harness.Gateway();

        await gateway.PowerAsync(new VirtualServerPowerOrder(ServiceId, ProvisioningRef, VirtualServerPowerAction.Stop), CancellationToken.None);
        var start = () => gateway.PowerAsync(new VirtualServerPowerOrder(ServiceId, ProvisioningRef, VirtualServerPowerAction.Start), CancellationToken.None);
        var reboot = () => gateway.PowerAsync(new VirtualServerPowerOrder(ServiceId, ProvisioningRef, VirtualServerPowerAction.Reboot), CancellationToken.None);

        (await start.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        (await reboot.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_LIMIT_REACHED);
    }

    /// <summary>An action the platform already did or accepted is success; one it cannot find, cannot do or refuses is a refusal with its code.</summary>
    /// <param name="outcome">What the plugin answers.</param>
    /// <param name="code">The code the host refuses with, or <see langword="null"/> for success.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(PanelOperationOutcome.Succeeded, null)]
    [InlineData(PanelOperationOutcome.AlreadyApplied, null)]
    [InlineData(PanelOperationOutcome.Pending, null)]
    [InlineData(PanelOperationOutcome.NotFound, HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND)]
    [InlineData(PanelOperationOutcome.NotSupported, HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED)]
    [InlineData(PanelOperationOutcome.Refused, HostpanelErrorCodes.PANEL_ACCESS_DENIED)]
    public async Task Power_AnswerIsMappedOntoThePortAsync(PanelOperationOutcome outcome, string? code)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Reboot = new PanelActionResult(outcome, outcome is PanelOperationOutcome.Refused ? PanelRefusalReason.AccessDenied : null);

        var act = () => harness.Gateway().PowerAsync(new VirtualServerPowerOrder(ServiceId, ProvisioningRef, VirtualServerPowerAction.Reboot), CancellationToken.None);

        if (code is null)
        {
            await act.Should().NotThrowAsync();
        }
        else
        {
            (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(code);
        }
    }

    /// <summary>The forced power off reaches the plugin's own operation, not the graceful stop, with the service, the reference and the stored server.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task PowerOff_HandsThePluginTheServerAndTheReferenceAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPowerOffPlugin));

        await harness.Gateway().PowerOffAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        var context = harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<PanelAccountContext>().Which;
        context.Server.ServerId.Should().Be(harness.Server.Id);
        context.Server.Password.Should().Be(PanelPluginHarness.ServerPassword);
        context.Service.Should().Be(new PanelService(ServiceId, ProvisioningRef));
    }

    /// <summary>A plugin that does not implement the capability answers not supported, and is never asked.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task PowerOff_PluginWithoutTheCapability_IsNotSupportedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var act = () => harness.Gateway().PowerOffAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        harness.VirtualServerScript.Received.Should().BeEmpty();
    }

    /// <summary>The answer to a forced power off is mapped onto the port the way every power action's is.</summary>
    /// <param name="outcome">What the plugin answers.</param>
    /// <param name="code">The code the host refuses with, or <see langword="null"/> for success.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(PanelOperationOutcome.Succeeded, null)]
    [InlineData(PanelOperationOutcome.AlreadyApplied, null)]
    [InlineData(PanelOperationOutcome.Pending, null)]
    [InlineData(PanelOperationOutcome.NotFound, HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND)]
    [InlineData(PanelOperationOutcome.NotSupported, HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED)]
    [InlineData(PanelOperationOutcome.Refused, HostpanelErrorCodes.PANEL_ACCESS_DENIED)]
    public async Task PowerOff_AnswerIsMappedOntoThePortAsync(PanelOperationOutcome outcome, string? code)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPowerOffPlugin));
        harness.VirtualServerScript.PowerOff = new PanelActionResult(outcome, outcome is PanelOperationOutcome.Refused ? PanelRefusalReason.AccessDenied : null);

        var act = () => harness.Gateway().PowerOffAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        if (code is null)
        {
            await act.Should().NotThrowAsync();
        }
        else
        {
            (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(code);
        }
    }

    /// <summary>A rebuild hands the plugin the image and the requested password, and answers the requested one when the platform applied it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Rebuild_AnswersTheRequestedPasswordWhenThePlatformAppliedItAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var answer = await harness.Gateway().RebuildAsync(
            new VirtualServerRebuildOrder(ServiceId, ProvisioningRef, "img-debian", RequestedPassword), CancellationToken.None);

        answer.Password.Should().Be(RequestedPassword);
        var context = harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<VirtualServerRebuildContext>().Which;
        context.Service.Should().Be(new PanelService(ServiceId, ProvisioningRef));
        context.ImageId.Should().Be("img-debian");
        context.RootPassword.Should().Be(RequestedPassword);
        context.Server.Password.Should().Be(PanelPluginHarness.ServerPassword);
        context.SshPublicKey.Should().BeNull();
    }

    /// <summary>A rebuild hands the plugin the service's SSH public key again, since the rebuild erases the keys of the earlier install.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Rebuild_PassesTheServiceSshKeyToThePluginAsync()
    {
        const string key = "ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIOMqqnkVzrm0SdG6UOoqKLsabgH5C9okWi0dh2l9GKJl rebuild@test";
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        await harness.Gateway().RebuildAsync(
            new VirtualServerRebuildOrder(ServiceId, ProvisioningRef, "img-debian", RequestedPassword) { SshPublicKey = key },
            CancellationToken.None);

        var context = harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<VirtualServerRebuildContext>().Which;
        context.SshPublicKey.Should().Be(key);
    }

    /// <summary>A password the platform generated because it could not set the requested one is the one answered, for a rebuild and for a reset.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RebuildAndReset_AnswerThePasswordThePlatformGeneratedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var generated = ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword("generated-secret-2"));
        harness.VirtualServerScript.Rebuild = generated;
        harness.VirtualServerScript.ResetPassword = generated;
        var gateway = harness.Gateway();

        var rebuilt = await gateway.RebuildAsync(new VirtualServerRebuildOrder(ServiceId, ProvisioningRef, "img-debian", RequestedPassword), CancellationToken.None);
        var reset = await gateway.ResetRootPasswordAsync(new ChangeAccountPasswordOrder(ServiceId, ProvisioningRef, RequestedPassword), CancellationToken.None);

        rebuilt.Password.Should().Be("generated-secret-2");
        reset.Password.Should().Be("generated-secret-2");
    }

    /// <summary>
    /// A platform that answers a rebuild or a reset with no root password applied none of the requested one: the gateway answers no
    /// password and carries the flag, whatever password the plugin put next to it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RebuildAndReset_SshKeyOnly_AnswerNoPasswordAndCarryTheFlagAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var keyOnly = ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword(null) { SshKeyOnly = true });
        harness.VirtualServerScript.Rebuild = keyOnly;
        harness.VirtualServerScript.ResetPassword = keyOnly;
        var gateway = harness.Gateway();

        var rebuilt = await gateway.RebuildAsync(new VirtualServerRebuildOrder(ServiceId, ProvisioningRef, "img-debian", RequestedPassword), CancellationToken.None);
        var reset = await gateway.ResetRootPasswordAsync(new ChangeAccountPasswordOrder(ServiceId, ProvisioningRef, RequestedPassword), CancellationToken.None);

        rebuilt.Should().Be(new VirtualServerPasswordDto(null, SshKeyOnly: true));
        reset.Should().Be(new VirtualServerPasswordDto(null, SshKeyOnly: true));
    }

    /// <summary>A reset hands the plugin the requested password and answers it when the platform applied it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Reset_HandsThePluginThePasswordAndAnswersItAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var answer = await harness.Gateway().ResetRootPasswordAsync(
            new ChangeAccountPasswordOrder(ServiceId, ProvisioningRef, RequestedPassword), CancellationToken.None);

        answer.Password.Should().Be(RequestedPassword);
        var context = harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<PanelChangePasswordContext>().Which;
        context.Service.Should().Be(new PanelService(ServiceId, ProvisioningRef));
        context.NewPassword.Should().Be(RequestedPassword);
    }

    /// <summary>A refusal of a rebuild or a reset is mapped to its code: an unknown image, a rejected password, an unsupported operation, a missing server.</summary>
    /// <param name="outcome">What the plugin answers.</param>
    /// <param name="reason">The refusal reason, when it refuses.</param>
    /// <param name="code">The code the host refuses with.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(PanelOperationOutcome.Refused, PanelRefusalReason.ImageUnknown, HostpanelErrorCodes.PANEL_IMAGE_UNKNOWN)]
    [InlineData(PanelOperationOutcome.Refused, PanelRefusalReason.PasswordRejected, HostpanelErrorCodes.PANEL_PASSWORD_REJECTED)]
    [InlineData(PanelOperationOutcome.Refused, PanelRefusalReason.Other, HostpanelErrorCodes.PANEL_REFUSED)]
    [InlineData(PanelOperationOutcome.NotSupported, null, HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED)]
    [InlineData(PanelOperationOutcome.NotFound, null, HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND)]
    public async Task RebuildAndReset_RefusalIsMappedToItsCodeAsync(PanelOperationOutcome outcome, PanelRefusalReason? reason, string code)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var answer = new ValueResult<VirtualServerRootPassword, PanelRefusalReason>(outcome, null, reason);
        harness.VirtualServerScript.Rebuild = answer;
        harness.VirtualServerScript.ResetPassword = answer;
        var gateway = harness.Gateway();

        var rebuild = () => gateway.RebuildAsync(new VirtualServerRebuildOrder(ServiceId, ProvisioningRef, "img-debian", RequestedPassword), CancellationToken.None);
        var reset = () => gateway.ResetRootPasswordAsync(new ChangeAccountPasswordOrder(ServiceId, ProvisioningRef, RequestedPassword), CancellationToken.None);

        (await rebuild.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(code);
        (await reset.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(code);
    }

    /// <summary>What the host sends a plugin and what it answers a client prints without a password.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Passwords_NeverPrintAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Rebuild = ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword("generated-secret-2"));

        var answer = await harness.Gateway().RebuildAsync(
            new VirtualServerRebuildOrder(ServiceId, ProvisioningRef, "img-debian", RequestedPassword), CancellationToken.None);

        new VirtualServerRebuildOrder(ServiceId, ProvisioningRef, "img-debian", RequestedPassword).ToString().Should().NotContain(RequestedPassword);
        answer.ToString().Should().NotContain("generated-secret-2");
        harness.VirtualServerScript.Received.Single().ToString().Should().NotContain(RequestedPassword).And.NotContain(PanelPluginHarness.ServerPassword);
    }

    /// <summary>
    /// Nothing a rebuild, a reset or a console carries reaches the log: not the requested password, not the generated one, not an
    /// accepted address and not a refused one, so a log shipped to a third party never holds a credential.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Passwords_AndConsoleAddresses_NeverReachTheLogAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        var log = new CapturingLogger<Innovayse.Hostpanel.Infrastructure.Provisioning.PanelPluginVirtualServerGateway>();
        var gateway = harness.Gateway(log);
        var generated = ValueResult<VirtualServerRootPassword, PanelRefusalReason>.Done(new VirtualServerRootPassword("generated-secret-2"));
        harness.VirtualServerScript.Rebuild = generated;
        harness.VirtualServerScript.ResetPassword = generated;

        await gateway.RebuildAsync(new VirtualServerRebuildOrder(ServiceId, ProvisioningRef, "img-debian", RequestedPassword), CancellationToken.None);
        await gateway.ResetRootPasswordAsync(new ChangeAccountPasswordOrder(ServiceId, ProvisioningRef, RequestedPassword), CancellationToken.None);
        await gateway.CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);
        harness.VirtualServerScript.Console = ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
            new VirtualServerConsole("http://console.example.test/secret-session", TestMoments.Present().AddMinutes(5)));
        var refused = () => gateway.CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);
        await refused.Should().ThrowAsync<DomainRuleException>();

        log.Messages.Should().NotBeEmpty("the refused console is logged, without its address");
        string.Join(Environment.NewLine, log.Messages).Should()
            .NotContain(RequestedPassword).And.NotContain("generated-secret-2")
            .And.NotContain("console.example.test").And.NotContain("secret-session").And.NotContain("session/abc");
    }

    /// <summary>An https console address that expires soon is answered as the plugin gave it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Console_AcceptedAddress_IsAnsweredWithItsExpiryAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin), serverModule: null, extraCapabilities: PluginCapabilities.VirtualServerConsole);
        var expiresAt = TestMoments.Present().AddMinutes(5);
        harness.VirtualServerScript.Console = ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
            new VirtualServerConsole("https://console.example.test:8443/vnc?token=abc", expiresAt));

        var answer = await harness.Gateway().CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        answer.Url.Should().Be("https://console.example.test:8443/vnc?token=abc");
        answer.ExpiresAt.Should().Be(expiresAt);
        answer.ToString().Should().NotContain("token=abc");
        harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<PanelAccountContext>()
            .Which.Service.Should().Be(new PanelService(ServiceId, ProvisioningRef));
    }

    /// <summary>
    /// A console address the host will not hand on is refused whatever the plugin says: plain http, user info, a relative or garbled
    /// address, no expiry, an expiry in the past or one beyond the cap.
    /// </summary>
    /// <param name="url">The address the plugin answers.</param>
    /// <param name="minutes">Minutes from now the plugin says it expires, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("http://console.example.test/vnc?token=abc", 5)]
    [InlineData("https://user:pass@console.example.test/vnc", 5)]
    [InlineData("https://user@console.example.test/vnc", 5)]
    [InlineData("/vnc?token=abc", 5)]
    [InlineData("not a link", 5)]
    [InlineData("javascript:alert(1)", 5)]
    [InlineData("https://console.example.test/vnc?token=abc", null)]
    [InlineData("https://console.example.test/vnc?token=abc", -1)]
    [InlineData("https://console.example.test/vnc?token=abc", 61)]
    [InlineData("https://console.example.test/vnc?token=abc", 100_000)]
    public async Task Console_UnacceptableAddress_IsRefusedAsAnUpstreamFailureAsync(string url, int? minutes)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Console = ValueResult<VirtualServerConsole, PanelRefusalReason>.Done(
            new VirtualServerConsole(url, minutes is { } m ? TestMoments.Present().AddMinutes(m) : null));

        var act = () => harness.Gateway().CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        var thrown = (await act.Should().ThrowAsync<DomainRuleException>()).Which;
        thrown.Code.Should().Be(HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED);
        thrown.Message.Should().NotContain("token=abc").And.NotContain(url);
    }

    /// <summary>A platform with no console, or no such server, is refused with its code.</summary>
    /// <param name="outcome">What the plugin answers.</param>
    /// <param name="code">The code the host refuses with.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(PanelOperationOutcome.NotSupported, HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED)]
    [InlineData(PanelOperationOutcome.NotFound, HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND)]
    [InlineData(PanelOperationOutcome.Refused, HostpanelErrorCodes.PANEL_REFUSED)]
    public async Task Console_RefusalIsMappedToItsCodeAsync(PanelOperationOutcome outcome, string code)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Console = new ValueResult<VirtualServerConsole, PanelRefusalReason>(
            outcome, null, outcome is PanelOperationOutcome.Refused ? PanelRefusalReason.Other : null);

        var act = () => harness.Gateway().CreateConsoleAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(code);
    }

    /// <summary>A reading is answered in the host's own types, with the state mapped and the figures as the platform gave them.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Usage_IsAnsweredInTheHostsOwnTypesAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var usage = await harness.Gateway().GetUsageAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        usage.State.Should().Be(VirtualServerState.Running);
        usage.CpuPercent.Should().Be(12.5);
        usage.MemoryUsedBytes.Should().Be(1024);
        usage.MemoryLimitBytes.Should().Be(2048);
        usage.DiskUsedBytes.Should().Be(10);
        usage.DiskLimitBytes.Should().Be(100);
        usage.BandwidthUsedBytes.Should().Be(5);
        usage.BandwidthLimitBytes.Should().Be(500);
        usage.ReadAt.Should().Be(TestMoments.Seeded);
    }

    /// <summary>Every platform state maps to the host's; a figure that cannot be one is dropped and a processor use above 100 is shown as 100.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Usage_ImpossibleFiguresAreDroppedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Usage = ValueResult<VirtualServerUsage, PanelRefusalReason>.Done(
            new VirtualServerUsage((VirtualServerPowerState)99, 250d, -1, null, long.MaxValue, 0, -5, 7, TestMoments.Seeded));

        var usage = await harness.Gateway().GetUsageAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        usage.State.Should().BeNull();
        usage.CpuPercent.Should().Be(100d);
        usage.MemoryUsedBytes.Should().BeNull();
        usage.MemoryLimitBytes.Should().BeNull();
        usage.DiskUsedBytes.Should().Be(long.MaxValue);
        usage.DiskLimitBytes.Should().Be(0);
        usage.BandwidthUsedBytes.Should().BeNull();
        usage.BandwidthLimitBytes.Should().Be(7);
    }

    /// <summary>A processor use that is not a number is dropped.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Usage_NotANumberCpu_IsDroppedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Usage = ValueResult<VirtualServerUsage, PanelRefusalReason>.Done(
            new VirtualServerUsage(VirtualServerPowerState.Stopped, double.NaN, null, null, null, null, null, null, TestMoments.Seeded));

        var usage = await harness.Gateway().GetUsageAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        usage.CpuPercent.Should().BeNull();
        usage.State.Should().Be(VirtualServerState.Stopped);
    }

    /// <summary>Each platform state maps to the host's state of the same name.</summary>
    /// <param name="state">The state the plugin reports.</param>
    /// <param name="expected">The host's state.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(VirtualServerPowerState.Running, VirtualServerState.Running)]
    [InlineData(VirtualServerPowerState.Stopped, VirtualServerState.Stopped)]
    [InlineData(VirtualServerPowerState.Suspended, VirtualServerState.Suspended)]
    [InlineData(VirtualServerPowerState.Provisioning, VirtualServerState.Provisioning)]
    public async Task Usage_StateIsMappedAsync(VirtualServerPowerState state, VirtualServerState expected)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Usage = ValueResult<VirtualServerUsage, PanelRefusalReason>.Done(
            new VirtualServerUsage(state, null, null, null, null, null, null, null, TestMoments.Seeded));

        var usage = await harness.Gateway().GetUsageAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        usage.State.Should().Be(expected);
    }

    /// <summary>A platform that cannot read usage is refused with the not supported code.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Usage_NotSupported_IsRefusedWithItsCodeAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Usage = ValueResult<VirtualServerUsage, PanelRefusalReason>.NotSupported();

        var act = () => harness.Gateway().GetUsageAsync(new VirtualServerOrder(ServiceId, ProvisioningRef), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
    }

    /// <summary>The image list is answered in the host's own type, for the stored server.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Images_AreListedForTheStoredServerAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var images = await harness.Gateway().ListImagesAsync(CancellationToken.None);

        images.Select(i => (i.Id, i.Name)).Should().Equal(("img-ubuntu", "Ubuntu 24.04"), ("img-debian", "Debian 12"));
        harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<VirtualServerCatalogContext>()
            .Which.Server.ServerId.Should().Be(harness.Server.Id);
    }

    /// <summary>A platform that cannot list images is refused with the not supported code.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Images_NotSupported_IsRefusedWithItsCodeAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Images = ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>.NotSupported();

        var act = () => harness.Gateway().ListImagesAsync(CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
    }
}
