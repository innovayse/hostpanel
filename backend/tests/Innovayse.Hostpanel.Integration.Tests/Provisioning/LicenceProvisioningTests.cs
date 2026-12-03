using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Commands.ProvisionLicence;
using Innovayse.Hostpanel.Application.Provisioning.Commands.RetryPendingLicencesCron;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Domain.Servers.Enums;
using Innovayse.Hostpanel.Domain.Services;
using Innovayse.Hostpanel.Domain.Services.Enums;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// The licence product flow end to end on the host side, with the vendor replaced by a scripted <see cref="ILicenceGateway"/>:
/// <see cref="ProvisionLicenceCommand"/> stores the stable reference before the vendor is called and never sends a second one, keeps the
/// service Pending on every answer that is not an active licence for the service's own address; the client's order validates and
/// normalises the address server side; the hosting setup refuses a licence; and the client's licence routes answer only for the
/// caller's own licence service.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class LicenceProvisioningTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The module the fake gateway serves.</summary>
    private const string LicenceModule = "fake-licence";

    /// <summary>The vendor product the seeded licence product names.</summary>
    private const string VendorProduct = "vendor-solo";

    /// <summary>A public address every seeded licence is bound to (documentation ranges are refused by the shared validator).</summary>
    private const string Binding = "93.184.216.7";

    /// <summary>An issue stores the reference before the call, sends it, and activates the service on the vendor's reference.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_Created_StoresTheReferenceFirstAndActivatesAsync()
    {
        var gateway = new ScriptedLicenceGateway();
        var seeded = await SeedPendingLicenceServiceAsync();
        gateway.OnIssue = order =>
        {
            // The vendor is reached only after the reference is in the database: a lost answer must not lose it.
            StoredReference(seeded.ServiceId).Should().Be(order.Reference);
            return ProvisioningResult.Created("lic-1");
        };

        var outcome = await ProvisionAsync(gateway, seeded);

        outcome.IsSuccess.Should().BeTrue();
        var service = await ReadServiceAsync(seeded.ServiceId);
        service.Status.Should().Be(ServiceStatus.Active);
        service.ProvisioningRef.Should().Be("lic-1");
        service.ServerId.Should().Be(seeded.ServerId);
        gateway.Issued.Should().ContainSingle().Which.Should().Match<LicenceIssueOrder>(
            o => o.Binding == Binding && o.ProductId == VendorProduct && o.Reference == service.LicenceReference);
    }

    /// <summary>A vendor whose answer is lost leaves the service Pending, and the retry sends the very same reference.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_OutcomeUnknown_StaysPendingAndTheRetrySendsTheSameReferenceAsync()
    {
        var gateway = new ScriptedLicenceGateway();
        var seeded = await SeedPendingLicenceServiceAsync();
        gateway.OnIssue = _ => throw new DomainRuleException(HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN, "vendor unreachable");

        var first = await ProvisionAsync(gateway, seeded);

        first.ErrorCode.Should().Be(HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN);
        (await ReadServiceAsync(seeded.ServiceId)).Status.Should().Be(ServiceStatus.Pending);

        gateway.OnIssue = order => ProvisioningResult.AlreadyExists("lic-1", Binding);
        var retry = await ProvisionAsync(gateway, seeded);

        retry.IsSuccess.Should().BeTrue();
        gateway.Issued.Should().HaveCount(2);
        gateway.Issued.Select(o => o.Reference).Distinct().Should().ContainSingle();
    }

    /// <summary>
    /// The reseller account is pinned with the reference before the vendor is called, and the retry after a lost answer goes back to
    /// it even when the group would now select another account: the licence the first attempt may have bought lives there.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_OutcomeUnknown_TheRetryReusesThePinnedAccountAsync()
    {
        var gateway = new ScriptedLicenceGateway();
        var seeded = await SeedPendingLicenceServiceAsync();
        gateway.OnIssue = _ =>
        {
            // The account is pinned with the reference before the vendor is reached: a lost answer must not lose it.
            StoredServerId(seeded.ServiceId).Should().Be(seeded.ServerId);
            throw new DomainRuleException(HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN, "vendor unreachable");
        };

        var first = await ProvisionAsync(gateway, seeded);

        first.ErrorCode.Should().Be(HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN);
        var pending = await ReadServiceAsync(seeded.ServiceId);
        pending.Status.Should().Be(ServiceStatus.Pending);
        pending.ServerId.Should().Be(seeded.ServerId);

        int otherServerId;
        using (var scope = factory.Services.CreateScope())
        {
            otherServerId = (await ProvisioningTestSeeds.SeedServerAsync(scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>())).Id;
        }

        gateway.OnIssue = _ => ProvisioningResult.AlreadyExists("lic-1", Binding);
        var retry = await ProvisionAsync(gateway, seeded with { ServerId = otherServerId });

        retry.IsSuccess.Should().BeTrue();
        gateway.IssuedOn.Should().Equal(seeded.ServerId, seeded.ServerId);
        (await ReadServiceAsync(seeded.ServiceId)).ServerId.Should().Be(seeded.ServerId);
    }

    /// <summary>A licence the vendor is still issuing never activates the service.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_Pending_KeepsTheServicePendingAsync()
    {
        var gateway = new ScriptedLicenceGateway { OnIssue = _ => ProvisioningResult.Pending("lic-1") };
        var seeded = await SeedPendingLicenceServiceAsync();

        var outcome = await ProvisionAsync(gateway, seeded);

        outcome.ErrorCode.Should().Be(HostpanelErrorCodes.PROVISIONING_PENDING);
        (await ReadServiceAsync(seeded.ServiceId)).Status.Should().Be(ServiceStatus.Pending);
    }

    /// <summary>A licence the vendor already holds for another address is a conflict for staff, never an activation.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_ExistingLicenceForAnotherAddress_IsAConflictAsync()
    {
        var gateway = new ScriptedLicenceGateway { OnIssue = _ => ProvisioningResult.AlreadyExists("lic-9", "93.184.216.9") };
        var seeded = await SeedPendingLicenceServiceAsync();

        var outcome = await ProvisionAsync(gateway, seeded);

        outcome.ErrorCode.Should().Be(HostpanelErrorCodes.PROVISIONING_ACCOUNT_CONFLICT);
        (await ReadServiceAsync(seeded.ServiceId)).Status.Should().Be(ServiceStatus.Pending);
    }

    /// <summary>
    /// A failure only staff can cure (here a licence bound to another address) is recorded on the service, and the automatic retry no
    /// longer sends it to the vendor.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Cron_TerminalOutcome_MarksTheServiceFailedAndIsNotRetriedAsync()
    {
        var gateway = new ScriptedLicenceGateway { OnIssue = _ => ProvisioningResult.AlreadyExists("lic-9", "93.184.216.9") };
        var seeded = await SeedPendingLicenceServiceAsync(fromOrderLine: true);

        (await RunCronAsync(gateway, seeded)).Should().Be(1);
        var failed = await ReadServiceAsync(seeded.ServiceId);
        failed.ProvisioningFailureCode.Should().Be(HostpanelErrorCodes.PROVISIONING_ACCOUNT_CONFLICT);
        failed.Status.Should().Be(ServiceStatus.Pending);

        await RunCronAsync(gateway, seeded);
        gateway.Issued.Count(o => o.Reference == failed.LicenceReference).Should().Be(1);
    }

    /// <summary>A transient failure leaves no failure record, so the automatic retry tries the service again and activates it.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Cron_TransientOutcome_IsRetriedAsync()
    {
        var gateway = new ScriptedLicenceGateway { OnIssue = _ => throw new DomainRuleException(HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN, "vendor unreachable") };
        var seeded = await SeedPendingLicenceServiceAsync(fromOrderLine: true);

        await RunCronAsync(gateway, seeded);
        var waiting = await ReadServiceAsync(seeded.ServiceId);
        waiting.ProvisioningFailureCode.Should().BeNull();

        gateway.OnIssue = _ => ProvisioningResult.Created("lic-1");
        await RunCronAsync(gateway, seeded);

        gateway.Issued.Count(o => o.Reference == waiting.LicenceReference).Should().Be(2);
        (await ReadServiceAsync(seeded.ServiceId)).Status.Should().Be(ServiceStatus.Active);
    }

    /// <summary>
    /// A service with no account pinned yet whose group has none with room is a capacity gap: nothing is recorded or pinned, and the
    /// automatic retry takes it up again and activates it once an account has room.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Cron_NoEligibleServerWithNothingPinned_IsRetriedAsync()
    {
        var gateway = new ScriptedLicenceGateway { OnIssue = _ => ProvisioningResult.Created("lic-1") };
        var seeded = await SeedPendingLicenceServiceAsync(fromOrderLine: true);

        (await ProvisionAsync(gateway, seeded, serverHasRoom: false)).ErrorCode.Should().Be(HostpanelErrorCodes.NO_ELIGIBLE_SERVER);
        await RunCronAsync(gateway, seeded, serverHasRoom: false);

        var waiting = await ReadServiceAsync(seeded.ServiceId);
        waiting.ProvisioningFailureCode.Should().BeNull();
        waiting.ServerId.Should().BeNull();
        waiting.Status.Should().Be(ServiceStatus.Pending);
        gateway.Issued.Should().BeEmpty();

        (await RunCronAsync(gateway, seeded)).Should().Be(1);
        var active = await ReadServiceAsync(seeded.ServiceId);
        active.Status.Should().Be(ServiceStatus.Active);
        active.ServerId.Should().Be(seeded.ServerId);
    }

    /// <summary>
    /// A service pinned to a reseller account that no longer exists is recorded as failed for staff and the automatic retry leaves it
    /// alone: another account must not be selected, since the licence an earlier attempt may have bought lives on the pinned one.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Cron_PinnedServerMissing_MarksTheServiceFailedAndIsNotRetriedAsync()
    {
        var gateway = new ScriptedLicenceGateway { OnIssue = _ => ProvisioningResult.Created("lic-1") };
        var seeded = await SeedPendingLicenceServiceAsync(fromOrderLine: true);
        const int missingServerId = int.MaxValue;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            var service = await context.ClientServices.SingleAsync(s => s.Id == seeded.ServiceId);
            service.PinServer(missingServerId);
            await context.SaveChangesAsync(CancellationToken.None);
        }

        await RunCronAsync(gateway, seeded);

        var failed = await ReadServiceAsync(seeded.ServiceId);
        failed.ProvisioningFailureCode.Should().Be(HostpanelErrorCodes.PROVISIONING_PINNED_SERVER_MISSING);
        failed.Status.Should().Be(ServiceStatus.Pending);
        failed.ServerId.Should().Be(missingServerId);

        // The next run skips the service, so the staff attempt is the one that still reports the missing account.
        await RunCronAsync(gateway, seeded);
        gateway.Issued.Should().BeEmpty();
        (await ProvisionAsync(gateway, seeded)).ErrorCode.Should().Be(HostpanelErrorCodes.PROVISIONING_PINNED_SERVER_MISSING);
        gateway.Issued.Should().BeEmpty();
    }

    /// <summary>A staff attempt still provisions a service that failed for a reason staff then cured, and clears the failure record.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_AfterATerminalOutcome_StaffRetrySucceedsAndClearsTheFailureAsync()
    {
        var gateway = new ScriptedLicenceGateway { OnIssue = _ => ProvisioningResult.AlreadyExists("lic-9", "93.184.216.9") };
        var seeded = await SeedPendingLicenceServiceAsync(fromOrderLine: true);
        (await ProvisionAsync(gateway, seeded)).ErrorCode.Should().Be(HostpanelErrorCodes.PROVISIONING_ACCOUNT_CONFLICT);
        (await ReadServiceAsync(seeded.ServiceId)).ProvisioningFailureCode.Should().Be(HostpanelErrorCodes.PROVISIONING_ACCOUNT_CONFLICT);

        gateway.OnIssue = _ => ProvisioningResult.Created("lic-1");
        (await ProvisionAsync(gateway, seeded)).IsSuccess.Should().BeTrue();

        var service = await ReadServiceAsync(seeded.ServiceId);
        service.Status.Should().Be(ServiceStatus.Active);
        service.ProvisioningFailureCode.Should().BeNull();
    }

    /// <summary>An active licence service is never issued again.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Issue_ActiveService_IsRefusedWithoutCallingTheVendorAsync()
    {
        var gateway = new ScriptedLicenceGateway { OnIssue = _ => ProvisioningResult.Created("lic-1") };
        var seeded = await SeedPendingLicenceServiceAsync();
        (await ProvisionAsync(gateway, seeded)).IsSuccess.Should().BeTrue();

        var again = await ProvisionAsync(gateway, seeded);

        again.ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_NOT_PENDING);
        gateway.Issued.Should().ContainSingle();
    }

    /// <summary>The client's order of a licence product needs a public address, refused server side whatever the form sent.</summary>
    /// <param name="binding">The address sent, or null for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("10.0.0.5")]
    [InlineData("127.0.0.1")]
    [InlineData("203.0.113.7")]
    [InlineData("not an address")]
    public async Task OrderMyService_LicenceWithoutAPublicAddress_IsRefusedAsync(string? binding)
    {
        var productId = (await SeedLicenceProductAsync()).ProductId;
        var http = await ClientHttpAsync();

        var response = await http.PostAsJsonAsync("/api/me/services", new { productId, billingCycle = "Monthly", licenceBinding = binding });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.LICENCE_BINDING_INVALID);
    }

    /// <summary>A valid address is stored on the new service in its normalised form.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task OrderMyService_LicenceWithAPublicAddress_StoresTheBindingAsync()
    {
        var productId = (await SeedLicenceProductAsync()).ProductId;
        var http = await ClientHttpAsync();

        var response = await http.PostAsJsonAsync("/api/me/services", new { productId, billingCycle = "Monthly", licenceBinding = $"  {Binding} " });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var serviceId = await response.Content.ReadFromJsonAsync<int>();
        var service = await ReadServiceAsync(serviceId);
        service.LicenceBinding.Should().Be(Binding);
        service.Status.Should().Be(ServiceStatus.Pending);
    }

    /// <summary>A binding sent for a product that is not a licence is never stored.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task OrderMyService_HostingWithABinding_IgnoresItAsync()
    {
        int productId;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            var group = ProductGroup.Create($"lic-host-{Guid.NewGuid():N}", null);
            context.ProductGroups.Add(group);
            await context.SaveChangesAsync(CancellationToken.None);
            var product = Product.Create(group.Id, "Hosting", null, null, null, "starter", ProductType.SharedHosting, 0m, 0m, TestMoments.Seeded);
            product.SetPrice("USD", BillingCycle.Monthly, 5m);
            context.Products.Add(product);
            await context.SaveChangesAsync(CancellationToken.None);
            productId = product.Id;
        }

        var http = await ClientHttpAsync();
        var response = await http.PostAsJsonAsync("/api/me/services", new { productId, billingCycle = "Monthly", licenceBinding = Binding });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await ReadServiceAsync(await response.Content.ReadFromJsonAsync<int>())).LicenceBinding.Should().BeNull();
    }

    /// <summary>The hosting setup wizard never stores hosting details on a licence or triggers its purchase.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SetupMyService_Licence_IsRefusedAsync()
    {
        var productId = (await SeedLicenceProductAsync()).ProductId;
        var http = await ClientHttpAsync();
        var ordered = await http.PostAsJsonAsync("/api/me/services", new { productId, billingCycle = "Monthly", licenceBinding = Binding });
        var serviceId = await ordered.Content.ReadFromJsonAsync<int>();

        var response = await http.PostAsJsonAsync(
            $"/api/me/services/{serviceId}/setup", new { domain = "example.com", username = "abcdef", password = "Passw0rd!x" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_LICENCE_NO_SETUP);
        var service = await ReadServiceAsync(serviceId);
        service.Status.Should().Be(ServiceStatus.Pending);
        service.Username.Should().BeNull();
    }

    /// <summary>A client can neither read nor move a licence of a service that is not theirs: both answer not found.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task MyLicence_ServiceOfAnotherClient_IsNotFoundAsync()
    {
        var seeded = await SeedPendingLicenceServiceAsync();
        var http = await ClientHttpAsync();

        var read = await http.GetAsync($"/api/me/services/{seeded.ServiceId}/licence");
        var rebind = await http.PostAsJsonAsync($"/api/me/services/{seeded.ServiceId}/licence/rebind", new { binding = "93.184.216.20" });

        read.StatusCode.Should().Be(HttpStatusCode.NotFound);
        rebind.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ProvisioningTestSeeds.CodeOfAsync(rebind)).Should().Be(HostpanelErrorCodes.SERVICE_NOT_FOUND);
    }

    /// <summary>The client's licence route refuses a service that is not a licence one.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task MyLicence_HostingService_IsNotALicenceAsync()
    {
        var http = factory.CreateClient();
        var owned = await ProvisioningTestSeeds.SeedOwnedServiceAsync(factory, http, await factory.GetAdminTokenAsync());
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", owned.OwnerToken);

        var response = await http.PostAsJsonAsync($"/api/me/services/{owned.ServiceId}/licence/rebind", new { binding = "93.184.216.20" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be(HostpanelErrorCodes.SERVICE_NOT_LICENCE);
    }

    /// <summary>A private address is refused by the request's validation, before ownership or the vendor are consulted.</summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task MyLicence_RebindToAPrivateAddress_IsRefusedAsync()
    {
        var http = factory.CreateClient();
        var owned = await ProvisioningTestSeeds.SeedOwnedServiceAsync(factory, http, await factory.GetAdminTokenAsync());
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", owned.OwnerToken);

        var response = await http.PostAsJsonAsync($"/api/me/services/{owned.ServiceId}/licence/rebind", new { binding = "192.168.1.10" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProvisioningTestSeeds.CodeOfAsync(response)).Should().Be("VALIDATION_ERROR");
    }

    /// <summary>Runs <see cref="ProvisionLicenceCommand"/> on a host whose vendor is <paramref name="gateway"/>.</summary>
    /// <param name="gateway">The scripted vendor.</param>
    /// <param name="seeded">The service and the reseller account it is issued from.</param>
    /// <param name="serverHasRoom">Whether the server selection finds the seeded account; <see langword="false"/> models a full group.</param>
    /// <returns>What the handler answered.</returns>
    private async Task<Result> ProvisionAsync(ScriptedLicenceGateway gateway, SeededLicence seeded, bool serverHasRoom = true)
    {
        await using var host = HostWith(gateway, seeded.ServerId, serverHasRoom);
        using var scope = host.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync<Result>(new ProvisionLicenceCommand(seeded.ServiceId));
    }

    /// <summary>Runs <see cref="RetryPendingLicencesCronCommand"/> on a host whose vendor is <paramref name="gateway"/>.</summary>
    /// <param name="gateway">The scripted vendor.</param>
    /// <param name="seeded">The service and the reseller account it is issued from.</param>
    /// <param name="serverHasRoom">Whether the server selection finds the seeded account; <see langword="false"/> models a full group.</param>
    /// <returns>How many issues the vendor received for the seeded service during the run.</returns>
    private async Task<int> RunCronAsync(ScriptedLicenceGateway gateway, SeededLicence seeded, bool serverHasRoom = true)
    {
        var reference = StoredReference(seeded.ServiceId);
        var before = gateway.Issued.Count(o => o.Reference == reference);
        await using var host = HostWith(gateway, seeded.ServerId, serverHasRoom);
        using var scope = host.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(new RetryPendingLicencesCronCommand());
        return gateway.Issued.Count(o => o.Reference == StoredReference(seeded.ServiceId)) - before;
    }

    /// <summary>Derives a host whose licence vendor is the scripted gateway and whose server selection picks the seeded account.</summary>
    /// <param name="gateway">The scripted vendor.</param>
    /// <param name="serverId">The reseller account's server id.</param>
    /// <param name="serverHasRoom">Whether the server selection finds the account; <see langword="false"/> selects none.</param>
    /// <returns>The derived host.</returns>
    private WebApplicationFactory<Program> HostWith(ScriptedLicenceGateway gateway, int serverId, bool serverHasRoom = true)
    {
        var server = serverHasRoom
            ? new ServerConnectionDto(serverId, "licence-account", LicenceModule, "vendor.example.test", null, null)
            : null;
        return factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ILicenceGatewayFactory>(new ScriptedLicenceGatewayFactory(gateway));
            services.AddSingleton<IServerSelector>(new FixedServerSelector(server));
        }));
    }

    /// <summary>Reads the stored licence reference of a service, outside any tracked session.</summary>
    /// <param name="serviceId">The service.</param>
    /// <returns>The stored reference.</returns>
    private string? StoredReference(int serviceId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return context.ClientServices.AsNoTracking().Where(s => s.Id == serviceId).Select(s => s.LicenceReference).Single();
    }

    /// <summary>Reads the stored server of a service, outside any tracked session.</summary>
    /// <param name="serviceId">The service.</param>
    /// <returns>The stored server id.</returns>
    private int? StoredServerId(int serviceId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return context.ClientServices.AsNoTracking().Where(s => s.Id == serviceId).Select(s => s.ServerId).Single();
    }

    /// <summary>Reads a service as stored.</summary>
    /// <param name="serviceId">The service.</param>
    /// <returns>The stored service row, read without tracking.</returns>
    private async Task<ClientService> ReadServiceAsync(int serviceId)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return await context.ClientServices.AsNoTracking().SingleAsync(s => s.Id == serviceId);
    }

    /// <summary>Registers a client and answers an HTTP client signed in as it.</summary>
    /// <returns>The signed-in client.</returns>
    private async Task<HttpClient> ClientHttpAsync()
    {
        var account = await ClientsTestSeeds.RegisterRealClientAsync(factory, "licence");
        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", await factory.GetClientTokenAsync(account.Email, ClientsTestSeeds.TestPassword));
        return http;
    }

    /// <summary>Seeds a server group with a reseller account and an active licence product placed on it.</summary>
    /// <returns>The product and the server.</returns>
    private async Task<(int ProductId, int ServerId)> SeedLicenceProductAsync()
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var serverGroup = ServerGroup.Create($"lic-grp-{Guid.NewGuid():N}", ServerFillType.LeastFull);
        context.ServerGroups.Add(serverGroup);
        var productGroup = ProductGroup.Create($"lic-{Guid.NewGuid():N}", null);
        context.ProductGroups.Add(productGroup);
        await context.SaveChangesAsync(CancellationToken.None);

        var server = await ProvisioningTestSeeds.SeedServerAsync(context);
        server.AssignToGroup(serverGroup.Id);

        var product = Product.Create(
            productGroup.Id, "Licence", null, null, null, null, ProductType.Licence, 0m, 0m, TestMoments.Seeded, serverGroupId: serverGroup.Id);
        product.SetLicenceProduct(VendorProduct);
        product.SetPrice("USD", BillingCycle.Monthly, 10m);
        context.Products.Add(product);
        await context.SaveChangesAsync(CancellationToken.None);
        return (product.Id, server.Id);
    }

    /// <summary>Seeds a Pending licence service of a new client, bound to <see cref="Binding"/>.</summary>
    /// <param name="fromOrderLine">Whether the service is created by a paid order line, the only kind the automatic retry takes up.</param>
    /// <returns>The service and its reseller account.</returns>
    private async Task<SeededLicence> SeedPendingLicenceServiceAsync(bool fromOrderLine = false)
    {
        var (productId, serverId) = await SeedLicenceProductAsync();
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Lena", "Licence", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        context.Clients.Add(client);
        await context.SaveChangesAsync(CancellationToken.None);

        var service = fromOrderLine
            ? ClientService.CreateOrdered(
                client.Id, productId, BillingCycle.Monthly, null, 0m, 0m, null, null, TestMoments.Seeded,
                orderItemId: Random.Shared.Next(1_000_000, int.MaxValue))
            : ClientService.Create(client.Id, productId, BillingCycle.Monthly, TestMoments.Seeded);
        service.RecordLicenceBinding(Binding);
        context.ClientServices.Add(service);
        await context.SaveChangesAsync(CancellationToken.None);
        return new SeededLicence(service.Id, serverId);
    }

    /// <summary>A seeded licence service and the reseller account it is issued from.</summary>
    /// <param name="ServiceId">The service.</param>
    /// <param name="ServerId">The reseller account's server id.</param>
    private sealed record SeededLicence(int ServiceId, int ServerId);

    /// <summary>A licence vendor whose issue answer each test scripts; it records every issue it receives.</summary>
    private sealed class ScriptedLicenceGateway : ILicenceGateway
    {
        /// <summary>Gets the issue orders received, in order.</summary>
        public List<LicenceIssueOrder> Issued { get; } = [];

        /// <summary>Gets the reseller accounts each issue was sent to, in order.</summary>
        public List<int> IssuedOn { get; } = [];

        /// <summary>Gets or sets the reseller account the factory last created the gateway for.</summary>
        public int CurrentServerId { get; set; }

        /// <summary>Gets or sets how an issue is answered.</summary>
        public Func<LicenceIssueOrder, ProvisioningResult> OnIssue { get; set; } = _ => ProvisioningResult.Created("lic-1");

        /// <inheritdoc/>
        public Task<ProvisioningResult> IssueAsync(LicenceIssueOrder req, CancellationToken ct)
        {
            Issued.Add(req);
            IssuedOn.Add(CurrentServerId);
            return Task.FromResult(OnIssue(req));
        }

        /// <inheritdoc/>
        public Task<LicenceInfo> GetAsync(LicenceOrder req, CancellationToken ct) =>
            Task.FromResult(new LicenceInfo(req.ProvisioningRef, VendorProduct, Binding, LicenceBindingType.IpAddress, LicenceState.Active, null));

        /// <inheritdoc/>
        public Task<LicenceInfo> RebindAsync(LicenceRebindOrder req, CancellationToken ct) =>
            Task.FromResult(new LicenceInfo(req.ProvisioningRef, req.ProductId, req.Binding, LicenceBindingType.IpAddress, LicenceState.Active, null));

        /// <inheritdoc/>
        public Task SuspendAsync(SuspendAccountOrder req, CancellationToken ct) => Task.CompletedTask;

        /// <inheritdoc/>
        public Task UnsuspendAsync(UnsuspendAccountOrder req, CancellationToken ct) => Task.CompletedTask;

        /// <inheritdoc/>
        public Task CancelAsync(TerminateAccountOrder req, CancellationToken ct) => Task.CompletedTask;

        /// <inheritdoc/>
        public Task<IReadOnlyList<LicenceProductDto>> ListProductsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<LicenceProductDto>>([]);
    }

    /// <summary>Hands out the one scripted gateway for the fake licence module.</summary>
    /// <param name="gateway">The scripted vendor.</param>
    private sealed class ScriptedLicenceGatewayFactory(ScriptedLicenceGateway gateway) : ILicenceGatewayFactory
    {
        /// <inheritdoc/>
        public Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyCollection<string>>([LicenceModule]);

        /// <inheritdoc/>
        public ILicenceGateway CreateFor(ServerConnectionDto server)
        {
            gateway.CurrentServerId = server.Id;
            return gateway;
        }
    }

    /// <summary>Selects the seeded reseller account whatever the group and modules, or none when the group is modelled as full.</summary>
    /// <param name="server">The account to select, or <see langword="null"/> for a group with no room.</param>
    private sealed class FixedServerSelector(ServerConnectionDto? server) : IServerSelector
    {
        /// <inheritdoc/>
        public Task<ServerConnectionDto?> SelectAsync(IReadOnlyCollection<string> modules, CancellationToken ct) =>
            Task.FromResult<ServerConnectionDto?>(server);

        /// <inheritdoc/>
        public Task<ServerConnectionDto?> SelectFromGroupAsync(int groupId, IReadOnlyCollection<string> modules, CancellationToken ct) =>
            Task.FromResult<ServerConnectionDto?>(server);

        /// <inheritdoc/>
        public Task<IReadOnlyCollection<string>> ModulesInUseAsync(IReadOnlyCollection<string> modules, CancellationToken ct) =>
            Task.FromResult<IReadOnlyCollection<string>>(modules);
    }
}
