using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
using Innovayse.Hostpanel.Infrastructure.Provisioning;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// <see cref="PanelPluginLicenceGateway"/> against a fake licence provider plugin built by the real activator: each operation hands
/// the plugin the context the SDK documents (the stored reseller account, the service and reference, the stable reference, the client's
/// per plugin reference), every answer the plugin can give is mapped onto the port the provisioning handlers use, a vendor that cannot
/// be reached never reads as a refusal, and no licence key or credential ever leaves the gateway.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PanelPluginLicenceGatewayTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>An active licence is answered as created, with the vendor's reference, and the plugin receives the full context.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_Active_IsCreatedAndHandsThePluginTheFullContextAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));

        var result = await harness.LicenceGateway().IssueAsync(Issue(), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.Created);
        result.ProvisioningRef.Should().Be("lic-1");
        var context = harness.LicenceScript.Received.Should().ContainSingle().Which.Should().BeOfType<LicenceIssueContext>().Which;
        context.Server.ServerId.Should().Be(harness.Server.Id);
        context.Server.Password.Should().Be(PanelPluginHarness.ServerPassword);
        context.Service.Should().Be(new PanelService(7, null));
        context.Client.ClientReference.Should().Be(harness.ClientReference(3)).And.NotBe("3");
        context.ProductId.Should().Be("vendor-solo");
        context.Binding.Should().Be(new LicenceBinding(LicenceBindingKind.IpAddress, "93.184.216.10"));
        context.Reference.Should().Be("hp-7-stable");
    }

    /// <summary>A retry sends the same reference and a licence the vendor already holds for it is answered as existing, never bought twice.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_Repeated_SendsTheSameReferenceAndFindsTheExistingLicenceAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        var gateway = harness.LicenceGateway();
        await gateway.IssueAsync(Issue(), CancellationToken.None);
        harness.LicenceScript.Issue = ValueResult<LicenceDetails, PanelRefusalReason>.AlreadyDone(
            FakeLicenceScript.Details("lic-1", "93.184.216.10", LicenceStatus.Active));

        var retry = await gateway.IssueAsync(Issue(), CancellationToken.None);

        retry.Outcome.Should().Be(ProvisioningOutcome.AlreadyExists);
        retry.ProvisioningRef.Should().Be("lic-1");
        retry.ExistingAccountDomain.Should().Be("93.184.216.10");
        harness.LicenceScript.Received.OfType<LicenceIssueContext>().Select(c => c.Reference).Should().OnlyContain(r => r == "hp-7-stable");
    }

    /// <summary>A licence the vendor is still issuing is pending, so the service never turns Active on it.</summary>
    /// <param name="operation">How the plugin reports the pending licence: the operation outcome or the licence's own status.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("outcome")]
    [InlineData("status")]
    public async Task Issue_Pending_IsPendingAsync(string operation)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        harness.LicenceScript.Issue = operation == "outcome"
            ? new ValueResult<LicenceDetails, PanelRefusalReason>(
                PanelOperationOutcome.Pending, FakeLicenceScript.Details("lic-wait", "93.184.216.10", LicenceStatus.Active), null)
            : ValueResult<LicenceDetails, PanelRefusalReason>.Done(FakeLicenceScript.Details("lic-wait", "93.184.216.10", LicenceStatus.Pending));

        var result = await harness.LicenceGateway().IssueAsync(Issue(), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.Pending);
        result.ProvisioningRef.Should().Be("lic-wait");
    }

    /// <summary>A licence that is not usable (suspended, expired, cancelled) never activates a service.</summary>
    /// <param name="status">The state the vendor reports.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(LicenceStatus.Suspended)]
    [InlineData(LicenceStatus.Expired)]
    [InlineData(LicenceStatus.Cancelled)]
    public async Task Issue_NotUsable_IsRefusedAsync(LicenceStatus status)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        harness.LicenceScript.Issue = ValueResult<LicenceDetails, PanelRefusalReason>.Done(FakeLicenceScript.Details("lic-1", "93.184.216.10", status));

        var result = await harness.LicenceGateway().IssueAsync(Issue(), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.Refused);
    }

    /// <summary>A vendor that cannot be reached throws: the outcome is unknown, never a refusal and never an activation.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_VendorUnreachable_ThrowsTheUnknownOutcomeCodeAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        harness.LicenceScript.Throw = new HttpRequestException("vendor down");

        var act = () => harness.LicenceGateway().IssueAsync(Issue(), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN);
    }

    /// <summary>An answer without a reference cannot be used by any later call, so it is refused.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_AnswerWithoutAReference_IsRefusedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        harness.LicenceScript.Issue = ValueResult<LicenceDetails, PanelRefusalReason>.Done(
            FakeLicenceScript.Details(string.Empty, "93.184.216.10", LicenceStatus.Active));

        var result = await harness.LicenceGateway().IssueAsync(Issue(), CancellationToken.None);

        result.Outcome.Should().Be(ProvisioningOutcome.Refused);
    }

    /// <summary>A refusal throws the reason's code, the address reasons included.</summary>
    /// <param name="reason">The reason the plugin gives.</param>
    /// <param name="code">The code the host answers.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(PanelRefusalReason.AddressInvalid, HostpanelErrorCodes.PANEL_ADDRESS_INVALID)]
    [InlineData(PanelRefusalReason.AddressTaken, HostpanelErrorCodes.PANEL_ADDRESS_TAKEN)]
    [InlineData(PanelRefusalReason.AccessDenied, HostpanelErrorCodes.PANEL_ACCESS_DENIED)]
    [InlineData(PanelRefusalReason.LimitReached, HostpanelErrorCodes.PANEL_LIMIT_REACHED)]
    [InlineData(PanelRefusalReason.Other, HostpanelErrorCodes.PANEL_REFUSED)]
    public async Task Issue_Refused_ThrowsTheReasonsCodeAsync(PanelRefusalReason reason, string code)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        harness.LicenceScript.Issue = ValueResult<LicenceDetails, PanelRefusalReason>.Refused(reason);

        var act = () => harness.LicenceGateway().IssueAsync(Issue(), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(code);
    }

    /// <summary>A binding the shared validator rejects never reaches the vendor.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_PrivateAddress_IsRefusedBeforeTheVendorIsAskedAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));

        var act = () => harness.LicenceGateway().IssueAsync(Issue() with { Binding = "10.0.0.5" }, CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.LICENCE_BINDING_INVALID);
        harness.LicenceScript.Received.Should().BeEmpty();
    }

    /// <summary>The licence is read without its key, and the plugin receives the service and the reference.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Get_ReadsTheLicenceWithoutItsKeyAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));

        var info = await harness.LicenceGateway().GetAsync(new LicenceOrder(7, "lic-1"), CancellationToken.None);

        info.Should().Be(new LicenceInfo("lic-1", "vendor-solo", "93.184.216.10", LicenceBindingType.IpAddress, LicenceState.Active, null));
        info.ToString().Should().NotContain("SECRET-LICENCE-KEY");
        var context = harness.LicenceScript.Received.Should().ContainSingle().Which.Should().BeOfType<PanelAccountContext>().Which;
        context.Service.Should().Be(new PanelService(7, "lic-1"));
    }

    /// <summary>A licence the vendor does not know is the not found code.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Get_UnknownLicence_ThrowsNotFoundAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        harness.LicenceScript.Get = ValueResult<LicenceDetails, PanelRefusalReason>.NotFound();

        var act = () => harness.LicenceGateway().GetAsync(new LicenceOrder(7, "lic-gone"), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND);
    }

    /// <summary>A rebind hands the plugin the new binding and the stable reference, and answers the licence as it is bound now.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Rebind_HandsThePluginTheNewBindingAndAnswersTheMovedLicenceAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));

        var info = await harness.LicenceGateway().RebindAsync(
            new LicenceRebindOrder(7, "lic-1", "vendor-solo", "93.184.216.20", "hp-7-stable"), CancellationToken.None);

        info.Binding.Should().Be("93.184.216.20");
        info.ProvisioningRef.Should().Be("lic-1");
        var context = harness.LicenceScript.Received.Should().ContainSingle().Which.Should().BeOfType<LicenceRebindContext>().Which;
        context.Binding.Should().Be(new LicenceBinding(LicenceBindingKind.IpAddress, "93.184.216.20"));
        context.Reference.Should().Be("hp-7-stable");
        context.Service.Should().Be(new PanelService(7, "lic-1"));
    }

    /// <summary>A rebind to an address the vendor already holds a licence for is the address taken code.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Rebind_AddressTaken_ThrowsTheAddressTakenCodeAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        harness.LicenceScript.Rebind = ValueResult<LicenceDetails, PanelRefusalReason>.Refused(PanelRefusalReason.AddressTaken);

        var act = () => harness.LicenceGateway().RebindAsync(
            new LicenceRebindOrder(7, "lic-1", "vendor-solo", "93.184.216.20", "hp-7-stable"), CancellationToken.None);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_ADDRESS_TAKEN);
    }

    /// <summary>Suspend, unsuspend and cancel succeed on a done, already done or accepted answer.</summary>
    /// <param name="operation">The operation under test.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("suspend")]
    [InlineData("unsuspend")]
    [InlineData("cancel")]
    public async Task Actions_AlreadyDone_AreSuccessAsync(string operation)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        var script = harness.LicenceScript;
        script.Suspend = script.Unsuspend = script.Cancel = PanelActionResult.AlreadyDone();

        await Run(harness.LicenceGateway(), operation);

        script.Received.Should().ContainSingle();
    }

    /// <summary>Cancelling a licence the vendor does not have counts as done, so a retry of a termination is safe.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Cancel_UnknownLicence_IsAlreadyGoneAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        harness.LicenceScript.Cancel = PanelActionResult.NotFound();

        var act = () => Run(harness.LicenceGateway(), "cancel");

        await act.Should().NotThrowAsync();
    }

    /// <summary>Suspending or unsuspending a licence the vendor does not have is the not found code.</summary>
    /// <param name="operation">The operation under test.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("suspend")]
    [InlineData("unsuspend")]
    public async Task Actions_UnknownLicence_ThrowNotFoundAsync(string operation)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        harness.LicenceScript.Suspend = harness.LicenceScript.Unsuspend = PanelActionResult.NotFound();

        var act = () => Run(harness.LicenceGateway(), operation);

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND);
    }

    /// <summary>
    /// A vendor that cannot suspend or unsuspend is not an error: the gateway returns, so the host changes the service on its own side
    /// only and the licence keeps running until it is cancelled at termination.
    /// </summary>
    /// <param name="operation">The operation under test.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("suspend")]
    [InlineData("unsuspend")]
    public async Task Toggles_NotSupported_AreHostSideOnlyAsync(string operation)
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        harness.LicenceScript.Suspend = harness.LicenceScript.Unsuspend = PanelActionResult.NotSupported();

        var act = () => Run(harness.LicenceGateway(), operation);

        await act.Should().NotThrowAsync();
        harness.LicenceScript.Received.Should().ContainSingle();
    }

    /// <summary>A cancel the vendor does not support is never treated as done: the licence would keep being billed.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Cancel_NotSupported_ThrowsAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        harness.LicenceScript.Cancel = PanelActionResult.NotSupported();

        var act = () => Run(harness.LicenceGateway(), "cancel");

        (await act.Should().ThrowAsync<DomainRuleException>()).Which.Code.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
    }

    /// <summary>A suspend hands the plugin the reason and the licence's reference.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Suspend_HandsThePluginTheReasonAndTheReferenceAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));

        await harness.LicenceGateway().SuspendAsync(new SuspendAccountOrder(7, "lic-1", "Overdue"), CancellationToken.None);

        var context = harness.LicenceScript.Received.Should().ContainSingle().Which.Should().BeOfType<PanelSuspendContext>().Which;
        context.Service.Should().Be(new PanelService(7, "lic-1"));
        context.Reason.Should().Be("Overdue");
    }

    /// <summary>The products the vendor lists are mapped, with what each can be bound to.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListProducts_MapsTheVendorsProductsAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));

        var products = await harness.LicenceGateway().ListProductsAsync(CancellationToken.None);

        products.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Id = "vendor-solo", Name = "Vendor Solo", Bindings = new[] { LicenceBindingType.IpAddress } });
    }

    /// <summary>Nothing the gateway answers or the contexts print carries the licence key or the reseller credentials.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task NoAnswerOrContextPrintsASecretAsync()
    {
        using var harness = await PanelPluginHarness.CreateAsync(factory, typeof(FakeLicencePlugin));
        var gateway = harness.LicenceGateway();

        var issued = await gateway.IssueAsync(Issue(), CancellationToken.None);
        var read = await gateway.GetAsync(new LicenceOrder(7, "lic-1"), CancellationToken.None);

        var printed = string.Concat(
            issued, read, string.Concat(harness.LicenceScript.Received.Select(c => c.ToString())), Issue());
        printed.Should().NotContain("SECRET-LICENCE-KEY").And.NotContain(PanelPluginHarness.ServerPassword)
            .And.NotContain("api-token-value").And.NotContain("owner@example.test");
    }

    /// <summary>Builds an issue order for service 7 and client 3 with the stable reference.</summary>
    /// <returns>The order.</returns>
    private static LicenceIssueOrder Issue()
    {
        return new LicenceIssueOrder(7, "vendor-solo", "93.184.216.10", "hp-7-stable", 3, "owner@example.test", "Olga Owner");
    }

    /// <summary>Runs one of the three account operations against service 7 and licence <c>lic-1</c>.</summary>
    /// <param name="gateway">The gateway.</param>
    /// <param name="operation">The operation: suspend, unsuspend or cancel.</param>
    /// <returns>A task that completes when the operation did.</returns>
    private static Task Run(PanelPluginLicenceGateway gateway, string operation)
    {
        return operation switch
        {
            "suspend" => gateway.SuspendAsync(new SuspendAccountOrder(7, "lic-1", "Overdue"), CancellationToken.None),
            "unsuspend" => gateway.UnsuspendAsync(new UnsuspendAccountOrder(7, "lic-1"), CancellationToken.None),
            _ => gateway.CancelAsync(new TerminateAccountOrder(7, "lic-1", "Cancelled"), CancellationToken.None),
        };
    }
}
