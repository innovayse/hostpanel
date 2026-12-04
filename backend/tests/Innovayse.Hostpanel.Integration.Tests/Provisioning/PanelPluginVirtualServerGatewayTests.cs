using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Infrastructure.Provisioning;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <see cref="PanelPluginVirtualServerGateway"/> against a fake virtual server plugin built by the real activator: each operation hands
/// the plugin the context the SDK documents (the stored server with its password, the service id and reference, the client's per
/// plugin reference), and every answer the plugin can give (done, already done, accepted, not found, refused, not supported, a throw)
/// is mapped onto the port the provisioning handlers use.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PanelPluginVirtualServerGatewayTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The four operations that answer a <c>PanelActionResult</c>, by name, each run against a gateway for service 7 and reference <c>vm-7</c>.</summary>
    private static readonly IReadOnlyDictionary<string, Func<PanelPluginVirtualServerGateway, Task>> Actions =
        new Dictionary<string, Func<PanelPluginVirtualServerGateway, Task>>
        {
            ["suspend"] = g => g.SuspendAsync(new SuspendAccountOrder(7, "vm-7", "Overdue"), CancellationToken.None),
            ["unsuspend"] = g => g.UnsuspendAsync(new UnsuspendAccountOrder(7, "vm-7"), CancellationToken.None),
            ["terminate"] = g => g.TerminateAsync(new TerminateAccountOrder(7, "vm-7", "Cancelled"), CancellationToken.None),
            ["change-plan"] = g => g.ChangePlanAsync(new ChangeAccountPackageOrder(7, "vm-7", "Pro"), CancellationToken.None),
        };

    /// <summary>Sets what one of the four account operations answers.</summary>
    private static readonly IReadOnlyDictionary<string, Action<FakeVirtualServerScript, PanelActionResult>> Scripted =
        new Dictionary<string, Action<FakeVirtualServerScript, PanelActionResult>>
        {
            ["suspend"] = (script, answer) => script.Suspend = answer,
            ["unsuspend"] = (script, answer) => script.Unsuspend = answer,
            ["terminate"] = (script, answer) => script.Terminate = answer,
            ["change-plan"] = (script, answer) => script.ChangePlan = answer,
        };

    /// <summary>A created server answers its reference, and the plugin receives the stored server, the service, the client's reference and the order's details.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_Created_HandsThePluginTheFullContextAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Create = ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(
            new VirtualServerInstance("vm-new", "203.0.113.50", null, null));

        var result = await harness.Gateway().ProvisionAsync(Order(), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.Created);
        result.ProvisioningRef.Should().Be("vm-new");
        result.AssignedPassword.Should().BeNull();
        var context = harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<VirtualServerCreateContext>().Which;
        context.Server.ServerId.Should().Be(harness.Server.Id);
        context.Server.Password.Should().Be(PanelPluginHarness.ServerPassword);
        context.Server.ApiToken.Should().Be("api-token-value");
        context.Service.Should().Be(new PanelService(7, null));
        context.Client.ClientReference.Should().Be(harness.ClientReference(3)).And.NotBe("3");
        context.Client.Email.Should().Be("owner@example.test");
        context.Client.Name.Should().Be("Olga Owner");
        context.Plan.Name.Should().Be("small");
        context.ImageId.Should().Be(VirtualServerProvisionOrder.NoImage);
        context.Name.Should().Be("vps1.example.com");
        context.RootPassword.Should().Be("pw-secret-1");
        context.SshPublicKey.Should().BeNull();
    }

    /// <summary>The context the plugin receives prints without the root password, the platform credentials or the client's contact.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_ContextPrintsNoSecretAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        await harness.Gateway().ProvisionAsync(Order(), CancellationToken.None);

        var text = harness.VirtualServerScript.Received.Single().ToString();
        text.Should().NotContain("pw-secret-1").And.NotContain(PanelPluginHarness.ServerPassword)
            .And.NotContain("api-token-value").And.NotContain("owner@example.test");
    }

    /// <summary>The order prints without its root password or the client's contact.</summary>
    [Fact]
    public void Order_PrintsNoSecret()
    {
        var text = Order().ToString();

        text.Should().NotContain("pw-secret-1").And.NotContain("owner@example.test").And.NotContain("Olga Owner");
    }

    /// <summary>A password the platform generated because it could not set the one it was sent is answered, so the host stores it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_GeneratedPassword_IsAnsweredAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Create = ValueResult<VirtualServerInstance, PanelRefusalReason>.Done(
            new VirtualServerInstance("vm-new", null, null, "generated-secret"));

        var result = await harness.Gateway().ProvisionAsync(Order(), CancellationToken.None);

        result.AssignedPassword.Should().Be("generated-secret");
        result.ToString().Should().NotContain("generated-secret");
    }

    /// <summary>A server the platform already holds under the name is the earlier attempt: answered as existing, under the service's own name.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_AlreadyApplied_IsAnExistingServerWithTheOrdersNameAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Create = ValueResult<VirtualServerInstance, PanelRefusalReason>.AlreadyDone(
            new VirtualServerInstance("vm-old", null, null, null) { PasswordUnknown = true });

        var result = await harness.Gateway().ProvisionAsync(Order(), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.AlreadyExists);
        result.ProvisioningRef.Should().Be("vm-old");
        result.ExistingAccountDomain.Should().Be("vps1.example.com");
    }

    /// <summary>A server the platform accepted and is still building is answered as pending, with the reference.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_Pending_IsPendingWithTheReferenceAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Create = new ValueResult<VirtualServerInstance, PanelRefusalReason>(
            PanelOperationOutcome.Pending, new VirtualServerInstance("vm-wait", null, null, null), null);

        var result = await harness.Gateway().ProvisionAsync(Order(), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.Pending);
        result.ProvisioningRef.Should().Be("vm-wait");
    }

    /// <summary>A refusal with a reason throws the reason's code; a reason the host does not name is the generic refusal.</summary>
    /// <param name="reason">The reason the plugin gives.</param>
    /// <param name="code">The code the host answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(PanelRefusalReason.PackageUnknown, HostpanelErrorCodes.PANEL_PACKAGE_UNKNOWN)]
    [InlineData(PanelRefusalReason.LimitReached, HostpanelErrorCodes.PANEL_LIMIT_REACHED)]
    [InlineData(PanelRefusalReason.AccessDenied, HostpanelErrorCodes.PANEL_ACCESS_DENIED)]
    [InlineData(PanelRefusalReason.ImageUnknown, HostpanelErrorCodes.PANEL_IMAGE_UNKNOWN)]
    [InlineData(PanelRefusalReason.NameInvalid, HostpanelErrorCodes.PANEL_REFUSED)]
    [InlineData(PanelRefusalReason.Other, HostpanelErrorCodes.PANEL_REFUSED)]
    public async Task Provision_Refused_ThrowsTheReasonsCodeAsync(PanelRefusalReason reason, string code)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Create = ValueResult<VirtualServerInstance, PanelRefusalReason>.Refused(reason);

        var act = () => harness.Gateway().ProvisionAsync(Order(), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(code);
    }

    /// <summary>A platform that cannot create servers is refused with the stable not supported code.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_NotSupported_ThrowsTheNotSupportedCodeAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Create = ValueResult<VirtualServerInstance, PanelRefusalReason>.NotSupported();

        var act = () => harness.Gateway().ProvisionAsync(Order(), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
    }

    /// <summary>An answer a create cannot give (not found), or a success without a reference, is a refused result the handler logs.</summary>
    /// <param name="outcome">The outcome the plugin answers.</param>
    /// <param name="reference">The reference it names, or null.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(PanelOperationOutcome.NotFound, "vm-1")]
    [InlineData(PanelOperationOutcome.Succeeded, null)]
    [InlineData(PanelOperationOutcome.Succeeded, " ")]
    [InlineData(PanelOperationOutcome.Pending, null)]
    public async Task Provision_UnusableAnswer_IsRefusedAsync(PanelOperationOutcome outcome, string? reference)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Create = new ValueResult<VirtualServerInstance, PanelRefusalReason>(
            outcome, reference is null ? null : new VirtualServerInstance(reference, null, null, null), null);

        var result = await harness.Gateway().ProvisionAsync(Order(), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.Refused);
        result.ErrorMessage.Should().NotBeNullOrWhiteSpace();
    }

    /// <summary>A plugin that throws leaves the outcome unknown (the server may exist), which the handler retries; nothing it said leaves the host.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_PluginThrows_IsAnUnknownOutcomeAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Throw = new InvalidOperationException("secret platform text");

        var act = () => harness.Gateway().ProvisionAsync(Order(), CancellationToken.None);

        var thrown = (await act.Should().ThrowAsync<DomainRuleException>()).Which;
        thrown.Code.Should().Be(HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN);
        thrown.Message.Should().NotContain("secret platform text");
    }

    /// <summary>A plugin that is switched off is unavailable: nothing is created.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Provision_SwitchedOffPlugin_IsUnavailableAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin), enabled: false);

        var act = () => harness.Gateway().ProvisionAsync(Order(), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE);
        harness.VirtualServerScript.Received.Should().BeEmpty();
    }

    /// <summary>Done, already done and accepted answers return normally for every account action, and the plugin got the service and reference.</summary>
    /// <param name="action">The action's name.</param>
    /// <param name="outcome">The outcome the plugin answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("suspend", PanelOperationOutcome.Succeeded)]
    [InlineData("suspend", PanelOperationOutcome.AlreadyApplied)]
    [InlineData("suspend", PanelOperationOutcome.Pending)]
    [InlineData("unsuspend", PanelOperationOutcome.Succeeded)]
    [InlineData("unsuspend", PanelOperationOutcome.AlreadyApplied)]
    [InlineData("unsuspend", PanelOperationOutcome.Pending)]
    [InlineData("terminate", PanelOperationOutcome.Succeeded)]
    [InlineData("terminate", PanelOperationOutcome.AlreadyApplied)]
    [InlineData("terminate", PanelOperationOutcome.Pending)]
    [InlineData("change-plan", PanelOperationOutcome.Succeeded)]
    [InlineData("change-plan", PanelOperationOutcome.AlreadyApplied)]
    [InlineData("change-plan", PanelOperationOutcome.Pending)]
    public async Task Action_DoneAlreadyDoneOrAccepted_ReturnsNormallyAsync(string action, PanelOperationOutcome outcome)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        Scripted[action](harness.VirtualServerScript, new PanelActionResult(outcome, null));

        await Actions[action](harness.Gateway());

        harness.VirtualServerScript.Received.Should().ContainSingle();
        ServiceOf(harness.VirtualServerScript.Received.Single()).Should().Be(new PanelService(7, "vm-7"));
    }

    /// <summary>A server the platform does not have, or an action it does not support, is refused with its own code; terminating a missing server is done.</summary>
    /// <param name="action">The action's name.</param>
    /// <param name="outcome">The outcome the plugin answers.</param>
    /// <param name="code">The code the host answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("suspend", PanelOperationOutcome.NotFound, HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND)]
    [InlineData("unsuspend", PanelOperationOutcome.NotFound, HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND)]
    [InlineData("change-plan", PanelOperationOutcome.NotFound, HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND)]
    [InlineData("suspend", PanelOperationOutcome.NotSupported, HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED)]
    [InlineData("unsuspend", PanelOperationOutcome.NotSupported, HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED)]
    [InlineData("terminate", PanelOperationOutcome.NotSupported, HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED)]
    [InlineData("change-plan", PanelOperationOutcome.NotSupported, HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED)]
    public async Task Action_NotFoundOrNotSupported_IsRefusedWithItsCodeAsync(string action, PanelOperationOutcome outcome, string code)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        Scripted[action](harness.VirtualServerScript, new PanelActionResult(outcome, null));

        var act = () => Actions[action](harness.Gateway());

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(code);
    }

    /// <summary>Terminating a server the platform no longer has is done: it is the state the caller asked for, so a retry is safe.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Terminate_NotFound_CountsAsDoneAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Terminate = PanelActionResult.NotFound();

        await Actions["terminate"](harness.Gateway());

        var context = harness.VirtualServerScript.Received.Single().Should().BeOfType<PanelTerminateContext>().Which;
        context.Service.Should().Be(new PanelService(7, "vm-7"));
        context.Reason.Should().Be("Cancelled");
    }

    /// <summary>A plugin that declares the scheduled terminate is terminated through it, and the date it answers reaches the caller.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Terminate_ScheduledPlugin_UsesTheScheduledTerminateAndAnswersTheDateAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerScheduledTerminatePlugin));
        var removal = TestMoments.Seeded.AddMonths(1);
        harness.VirtualServerScript.ScheduledTerminate = ValueResult<VirtualServerTermination, PanelRefusalReason>.Done(new VirtualServerTermination(removal));
        harness.VirtualServerScript.Terminate = PanelActionResult.Refused(PanelRefusalReason.AccessDenied);

        var termination = await harness.Gateway().TerminateAsync(new TerminateAccountOrder(7, "vm-7", "Cancelled"), CancellationToken.None);

        termination.RemovalScheduledAt.Should().Be(removal);
        var context = harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<PanelTerminateContext>().Which;
        context.Service.Should().Be(new PanelService(7, "vm-7"));
        context.Reason.Should().Be("Cancelled");
    }

    /// <summary>A scheduled terminate that answers a server already gone, with no date, leaves no date.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Terminate_ScheduledPlugin_AlreadyRemoved_AnswersNoDateAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerScheduledTerminatePlugin));
        harness.VirtualServerScript.ScheduledTerminate = ValueResult<VirtualServerTermination, PanelRefusalReason>.AlreadyDone(VirtualServerTermination.Removed);

        var termination = await harness.Gateway().TerminateAsync(new TerminateAccountOrder(7, "vm-7", "Cancelled"), CancellationToken.None);

        termination.RemovalScheduledAt.Should().BeNull();
    }

    /// <summary>A refused scheduled terminate throws the reason's code, so the service stays as it was.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Terminate_ScheduledPlugin_Refused_ThrowsTheReasonsCodeAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerScheduledTerminatePlugin));
        harness.VirtualServerScript.ScheduledTerminate = ValueResult<VirtualServerTermination, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);

        var act = () => harness.Gateway().TerminateAsync(new TerminateAccountOrder(7, "vm-7", "Cancelled"), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_ACCESS_DENIED);
    }

    /// <summary>A plugin without the scheduled terminate is terminated with the plain terminate, and the server is gone at once, so no date.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Terminate_PlainPlugin_UsesThePlainTerminateAndAnswersNoDateAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        var termination = await harness.Gateway().TerminateAsync(new TerminateAccountOrder(7, "vm-7", "Cancelled"), CancellationToken.None);

        termination.RemovalScheduledAt.Should().BeNull();
        harness.VirtualServerScript.Received.Should().ContainSingle().Which.Should().BeOfType<PanelTerminateContext>();
    }

    /// <summary>A refusal with a reason throws the reason's code for every account action.</summary>
    /// <param name="action">The action's name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("suspend")]
    [InlineData("unsuspend")]
    [InlineData("terminate")]
    [InlineData("change-plan")]
    public async Task Action_Refused_ThrowsTheReasonsCodeAsync(string action)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        Scripted[action](harness.VirtualServerScript, PanelActionResult.Refused(PanelRefusalReason.AccessDenied));

        var act = () => Actions[action](harness.Gateway());

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_ACCESS_DENIED);
    }

    /// <summary>A plugin that throws is a failure the handler logs, and nothing the plugin said leaves the host.</summary>
    /// <param name="action">The action's name.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("suspend")]
    [InlineData("unsuspend")]
    [InlineData("terminate")]
    [InlineData("change-plan")]
    public async Task Action_PluginThrows_IsAPluginCallFailureAsync(string action)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));
        harness.VirtualServerScript.Throw = new InvalidOperationException("platform said no");

        var act = () => Actions[action](harness.Gateway());

        (await act.Should().ThrowAsync<PanelPluginCallException>()).Which.Message.Should().NotContain("platform said no");
    }

    /// <summary>The reason and the plan reach the plugin in their contexts.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SuspendAndChangePlan_HandThePluginTheirValuesAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin));

        await Actions["suspend"](harness.Gateway());
        await Actions["change-plan"](harness.Gateway());

        var received = harness.VirtualServerScript.Received.ToList();
        received[0].Should().BeOfType<PanelSuspendContext>().Which.Reason.Should().Be("Overdue");
        received[1].Should().BeOfType<PanelChangePackageContext>().Which.Package.Name.Should().Be("Pro");
    }

    /// <summary>
    /// The server's stored password is read only after the plugin is resolved and available: a plugin that is off is refused before the
    /// database is touched (the context here is disposed, so a read would throw something else).
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Suspend_SwitchedOffPlugin_IsRefusedBeforeThePasswordIsReadAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeVirtualServerPlugin), enabled: false);
        using var scope = factory.Services.CreateScope();
        var closed = scope.ServiceProvider.GetRequiredService<Innovayse.Hostpanel.Infrastructure.Persistence.AppDbContext>();
        await closed.DisposeAsync();
        var gateway = new PanelPluginVirtualServerGateway(
            harness.PluginId,
            harness.Connection,
            harness.Caller,
            new PanelConnectionReader(closed),
            scope.ServiceProvider.GetRequiredService<Innovayse.Hostpanel.Application.Common.Interfaces.IPluginReferences>(),
            scope.ServiceProvider.GetRequiredService<Innovayse.Hostpanel.Application.Common.Interfaces.IClock>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PanelPluginVirtualServerGateway>.Instance);

        var act = () => gateway.SuspendAsync(new SuspendAccountOrder(7, "vm-7", "Overdue"), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_PLUGIN_UNAVAILABLE);
        harness.VirtualServerScript.Received.Should().BeEmpty();
    }

    /// <summary>Builds the order every create test sends.</summary>
    /// <returns>An order for service 7 on a plan named <c>small</c>.</returns>
    private static VirtualServerProvisionOrder Order()
    {
        return new VirtualServerProvisionOrder(
            7, "vps1.example.com", "small", VirtualServerProvisionOrder.NoImage, "pw-secret-1", 3, "owner@example.test", "Olga Owner");
    }

    /// <summary>Reads the service out of whichever context an account action sent.</summary>
    /// <param name="context">The context the plugin received.</param>
    /// <returns>The service the context names.</returns>
    private static PanelService ServiceOf(object context)
    {
        return context switch
        {
            PanelSuspendContext suspend => suspend.Service,
            PanelTerminateContext terminate => terminate.Service,
            PanelChangePackageContext change => change.Service,
            PanelAccountContext account => account.Service,
            _ => throw new InvalidOperationException($"Unexpected context {context.GetType().Name}."),
        };
    }
}
