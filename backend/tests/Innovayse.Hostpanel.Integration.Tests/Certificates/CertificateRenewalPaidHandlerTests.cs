using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Billing.Events;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Domain.Services;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Innovayse.Hostpanel.Integration.Tests.Certificates;

/// <summary>
/// <c>CertificateRenewalPaidHandler</c> against Postgres with a recording certificate gateway: a paid renewal renews the issued
/// certificate exactly once through the idempotent processor, and hands the renewal back to the client when a new CSR is needed.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class CertificateRenewalPaidHandlerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The authority's reference of the issued order every test starts from.</summary>
    private const string IssuedRef = "ord-1";

    /// <summary>A paid renewal places one renewal linked to the issued order; a repeated event buys nothing more.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PaidRenewal_RenewsOnce_LinkedToIssuedOrderAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var (serviceId, clientId) = await SeedIssuedAsync(host, Csr(HashAlgorithmName.SHA256));

        await PublishAsync(host, serviceId, clientId);
        await PublishAsync(host, serviceId, clientId);

        gateway.Renewals.Should().Equal(IssuedRef);
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Pending);
        order.ProvisioningRef.Should().Be("ord-2");
        order.PreviousProvisioningRef.Should().Be(IssuedRef);
        order.HasCertificate.Should().BeTrue();
    }

    /// <summary>A stored CSR that no longer passes the checks (SHA-1) sends the renewal to the client's CSR step; nothing is bought.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PaidRenewal_WeakStoredCsr_AwaitsNewCsrAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var (serviceId, clientId) = await SeedIssuedAsync(host, Csr(HashAlgorithmName.SHA1));

        await PublishAsync(host, serviceId, clientId);

        gateway.Renewals.Should().BeEmpty();
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.AwaitingConfiguration);
        order.PreviousProvisioningRef.Should().Be(IssuedRef);
        order.HasCertificate.Should().BeTrue();
    }

    /// <summary>An authority that refuses the renewal's request hands the paid renewal back to the client with the refusal's code.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PaidRenewal_RefusedRequest_AwaitsNewCsrWithCodeAsync()
    {
        var gateway = new RecordingCertificateGateway { RefuseWith = HostpanelErrorCodes.PANEL_CSR_INVALID };
        var host = Host(gateway);
        var (serviceId, clientId) = await SeedIssuedAsync(host, Csr(HashAlgorithmName.SHA256));

        await PublishAsync(host, serviceId, clientId);

        gateway.Renewals.Should().Equal(IssuedRef);
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.AwaitingConfiguration);
        order.PreviousProvisioningRef.Should().Be(IssuedRef);
        order.FailureCode.Should().Be(HostpanelErrorCodes.PANEL_CSR_INVALID);
    }

    /// <summary>
    /// The client's corrected request after a refused renewal, as <c>SubmitMyCertificateHandler</c> places it: a second refusal
    /// keeps the certificate a renewal that awaits a new request (linked to the issued order, the certificate still held, the
    /// refusal's code shown) without any further transition that could fail, and the next accepted request is placed as the
    /// renewal of the same issued order.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RefusedRenewal_ClientResubmits_StaysARenewalUntilPlacedAsync()
    {
        var gateway = new RecordingCertificateGateway { RefuseWith = HostpanelErrorCodes.PANEL_CSR_INVALID };
        var host = Host(gateway);
        var (serviceId, clientId) = await SeedIssuedAsync(host, Csr(HashAlgorithmName.SHA256));
        await PublishAsync(host, serviceId, clientId);

        var refusedAgain = await SubmitAndPlaceAsync(host, serviceId, clientId);

        refusedAgain.ErrorCode.Should().Be(HostpanelErrorCodes.PANEL_CSR_INVALID);
        var awaiting = await ReloadAsync(host, serviceId);
        awaiting.IsAwaitingRenewalRequest.Should().BeTrue();
        awaiting.PreviousProvisioningRef.Should().Be(IssuedRef);
        awaiting.ProvisioningRef.Should().BeNull();
        awaiting.FailureCode.Should().Be(HostpanelErrorCodes.PANEL_CSR_INVALID);
        awaiting.HasCertificate.Should().BeTrue();

        gateway.RefuseWith = null;
        var placed = await SubmitAndPlaceAsync(host, serviceId, clientId);

        placed.IsSuccess.Should().BeTrue();
        gateway.Renewals.Should().Equal(IssuedRef, IssuedRef, IssuedRef);
        var renewed = await ReloadAsync(host, serviceId);
        renewed.Status.Should().Be(CertificateOrderStatus.Pending);
        renewed.ProvisioningRef.Should().Be("ord-2");
        renewed.PreviousProvisioningRef.Should().Be(IssuedRef);
        renewed.FailureCode.Should().BeNull();
    }

    /// <summary>
    /// Two attempts that read the same version of a certificate (a renewal and a concurrent one, or the background job) cannot both
    /// renew it: the second attempt's claim fails on the order's concurrency token, before the authority is called.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ConcurrentRenewals_OnlyOneReachesTheAuthorityAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var (serviceId, clientId) = await SeedIssuedAsync(host, Csr(HashAlgorithmName.SHA256));

        using var first = host.Services.CreateScope();
        using var second = host.Services.CreateScope();
        var firstOrder = await TrackedAsync(first, serviceId);
        var secondOrder = await TrackedAsync(second, serviceId);
        var server = AuthorityAccount(firstOrder.ServerId);

        firstOrder.BeginRenewal(TestMoments.Seeded);
        var won = await first.ServiceProvider.GetRequiredService<CertificateOrderProcessor>().PlaceAsync(firstOrder, clientId, server, CancellationToken.None);
        secondOrder.BeginRenewal(TestMoments.Seeded);
        var lost = await second.ServiceProvider.GetRequiredService<CertificateOrderProcessor>().PlaceAsync(secondOrder, clientId, server, CancellationToken.None);

        won.IsSuccess.Should().BeTrue();
        lost.ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
        gateway.Renewals.Should().Equal(IssuedRef);
        var stored = await ReloadAsync(host, serviceId);
        stored.ProvisioningRef.Should().Be("ord-2");
        stored.PreviousProvisioningRef.Should().Be(IssuedRef);
    }

    /// <summary>A repeated event for a paid line whose renewal already completed does not renew the certificate again.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PaidRenewal_RepeatedAfterIssued_RenewsOnceAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var (serviceId, clientId) = await SeedIssuedAsync(host, Csr(HashAlgorithmName.SHA256));
        await PublishAsync(host, serviceId, clientId);
        await ChangeAsync(host, serviceId, order =>
            order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "02", TestMoments.Seeded, TestMoments.Seeded.AddYears(2), TestMoments.Seeded));

        await PublishAsync(host, serviceId, clientId);

        gateway.Renewals.Should().Equal(IssuedRef);
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Issued);
        order.HasRenewalFor(1).Should().BeTrue();
    }

    /// <summary>
    /// A renewal paid while the certificate is being reissued is not dropped: it is marked due on the certificate (once, however
    /// often the event is delivered), and nothing is bought while the reissue runs.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PaidRenewal_WhileReissuing_MarkedDueAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var (serviceId, clientId) = await SeedIssuedAsync(host, Csr(HashAlgorithmName.SHA256));
        await ChangeAsync(host, serviceId, ClaimReissue);

        await PublishAsync(host, serviceId, clientId);
        await PublishAsync(host, serviceId, clientId);

        gateway.Renewals.Should().BeEmpty();
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Reissuing);
        order.IsRenewalDue.Should().BeTrue();
        order.RenewalInvoiceItemId.Should().Be(1);
    }

    /// <summary>
    /// Once the reissue resolves back to issued, the background job's refresh starts the due renewal exactly once, and a late
    /// repeated event for the same paid line buys nothing more.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task DueRenewal_AfterReissueResolves_StartedOnceAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var (serviceId, clientId) = await SeedIssuedAsync(host, Csr(HashAlgorithmName.SHA256));
        await ChangeAsync(host, serviceId, ClaimReissue);
        await PublishAsync(host, serviceId, clientId);
        await ChangeAsync(host, serviceId, order => order.RecordReissueRefused(DateTimeOffset.UtcNow));

        var due = await ReloadAsync(host, serviceId);
        due.CanStartDueRenewal.Should().BeTrue();
        due.NextCheckAt.Should().NotBeNull();

        Result refreshed;
        using (var scope = host.Services.CreateScope())
        {
            var order = await TrackedAsync(scope, serviceId);
            refreshed = await scope.ServiceProvider.GetRequiredService<CertificateOrderProcessor>()
                .RefreshAsync(order, clientId, AuthorityAccount(order.ServerId), CancellationToken.None);
        }

        await PublishAsync(host, serviceId, clientId);

        refreshed.IsSuccess.Should().BeTrue();
        gateway.Renewals.Should().Equal(IssuedRef);
        var renewed = await ReloadAsync(host, serviceId);
        renewed.Status.Should().Be(CertificateOrderStatus.Pending);
        renewed.ProvisioningRef.Should().Be("ord-2");
        renewed.PreviousProvisioningRef.Should().Be(IssuedRef);
        renewed.IsRenewalDue.Should().BeFalse();
        renewed.HasRenewalFor(1).Should().BeTrue();
    }

    /// <summary>A service without a certificate is left alone.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PaidRenewal_NotACertificate_DoesNothingAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);

        await PublishAsync(host, int.MaxValue, 1);

        gateway.Renewals.Should().BeEmpty();
    }

    /// <summary>Builds a host whose certificate plugin is the recording gateway.</summary>
    /// <param name="gateway">The gateway.</param>
    /// <returns>The host.</returns>
    private WebApplicationFactory<Program> Host(RecordingCertificateGateway gateway) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICertificateGatewayFactory>();
            services.AddSingleton<ICertificateGatewayFactory>(new RecordingGatewayFactory(gateway));
        }));

    /// <summary>Publishes the applied renewal and waits for its handlers.</summary>
    /// <param name="host">The host.</param>
    /// <param name="serviceId">The service.</param>
    /// <param name="clientId">The client.</param>
    /// <returns>A task.</returns>
    private static async Task PublishAsync(WebApplicationFactory<Program> host, int serviceId, int clientId)
    {
        using var scope = host.Services.CreateScope();
        await scope.ServiceProvider.PublishAndWaitAsync(
            new ServiceRenewalAppliedEvent(serviceId, clientId, 1, 1) { OccurredAt = TestMoments.Seeded });
    }

    /// <summary>
    /// Submits a new request for a certificate awaiting one and places it, the steps <c>SubmitMyCertificateHandler</c> takes after
    /// its ownership and request checks.
    /// </summary>
    /// <param name="host">The host.</param>
    /// <param name="serviceId">The service.</param>
    /// <param name="clientId">The client.</param>
    /// <returns>What the processor answered.</returns>
    private static async Task<Result> SubmitAndPlaceAsync(WebApplicationFactory<Program> host, int serviceId, int clientId)
    {
        using var scope = host.Services.CreateScope();
        var order = await TrackedAsync(scope, serviceId);
        order.Submit(Csr(HashAlgorithmName.SHA256), "example.com", [], CertificateDcvMethod.Cname, null, null, TestMoments.Seeded);
        return await scope.ServiceProvider.GetRequiredService<CertificateOrderProcessor>()
            .PlaceAsync(order, clientId, AuthorityAccount(order.ServerId), CancellationToken.None);
    }

    /// <summary>Claims a reissue of an issued certificate, as <c>ReissueMyCertificateHandler</c> does before it calls the authority.</summary>
    /// <param name="order">The certificate.</param>
    private static void ClaimReissue(CertificateOrder order) =>
        order.ClaimReissue(
            new CertificateRequestDetails(Csr(HashAlgorithmName.SHA256), "example.com", [], CertificateDcvMethod.Cname, null, null),
            DateTimeOffset.UtcNow.AddMinutes(10),
            DateTimeOffset.UtcNow);

    /// <summary>Changes the stored certificate of a service and saves it, in a scope of its own.</summary>
    /// <param name="host">The host.</param>
    /// <param name="serviceId">The service.</param>
    /// <param name="change">The change.</param>
    /// <returns>A task.</returns>
    private static async Task ChangeAsync(WebApplicationFactory<Program> host, int serviceId, Action<CertificateOrder> change)
    {
        using var scope = host.Services.CreateScope();
        var order = await TrackedAsync(scope, serviceId);
        change(order);
        await scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>().SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Reads the certificate of a service, tracked by the scope's context.</summary>
    /// <param name="scope">The scope.</param>
    /// <param name="serviceId">The service.</param>
    /// <returns>The tracked certificate.</returns>
    private static Task<CertificateOrder> TrackedAsync(IServiceScope scope, int serviceId) =>
        scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>().CertificateOrders.FirstAsync(o => o.ServiceId == serviceId, CancellationToken.None);

    /// <summary>Describes the seeded authority account.</summary>
    /// <param name="serverId">The account's server id.</param>
    /// <returns>Its connection.</returns>
    private static ServerConnectionDto AuthorityAccount(int serverId) =>
        new(serverId, "ca", TestPanelModules.Primary, "ca.example.test", null, null);

    /// <summary>Reads the certificate of a service back from the database.</summary>
    /// <param name="host">The host.</param>
    /// <param name="serviceId">The service.</param>
    /// <returns>The stored certificate.</returns>
    private static async Task<CertificateOrder> ReloadAsync(WebApplicationFactory<Program> host, int serviceId)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        return await context.CertificateOrders.AsNoTracking().FirstAsync(o => o.ServiceId == serviceId, CancellationToken.None);
    }

    /// <summary>Seeds a client, an SSL product, an authority account and an active service with an issued certificate.</summary>
    /// <param name="host">The host.</param>
    /// <param name="csr">The CSR the certificate was ordered with.</param>
    /// <returns>The service and its client.</returns>
    private static async Task<(int ServiceId, int ClientId)> SeedIssuedAsync(WebApplicationFactory<Program> host, string csr)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();

        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        context.Clients.Add(client);
        var group = ProductGroup.Create($"certificate-renewal-{Guid.NewGuid():N}", null);
        context.ProductGroups.Add(group);
        var server = Server.Create(new ServerDetails(
            Name: $"ca-{Guid.NewGuid():N}",
            Hostname: "ca.example.test",
            IpAddress: "192.0.2.20",
            AssignedIpAddresses: null,
            Module: TestPanelModules.Primary,
            Username: "api",
            Credentials: new ServerCredentials("secret", null, null),
            UseSSL: true,
            MaxAccounts: null,
            IsDefault: false,
            IsDisabled: false,
            MonthlyCost: 0m,
            Datacenter: null,
            ServerStatusAddress: null,
            NameServers: ServerNameServers.None,
            AcceptsSelfSignedCertificate: false), TestMoments.Seeded);
        context.Servers.Add(server);
        await context.SaveChangesAsync(CancellationToken.None);

        var product = Product.Create(group.Id, "DV SSL", null, null, null, null, ProductType.Ssl, 10m, 10m, TestMoments.Seeded);
        context.Products.Add(product);
        await context.SaveChangesAsync(CancellationToken.None);

        var service = ClientService.Create(client.Id, product.Id, BillingCycle.Annual, TestMoments.Seeded);
        await ServicesTestSeeds.AddActivatedAsync(context, service, "ssl-ref", TestMoments.Seeded, server.Id);
        await context.SaveChangesAsync(CancellationToken.None);

        var order = CertificateOrder.Create(service.Id, server.Id, "dv", 12, TestMoments.Seeded);
        order.Submit(csr, "example.com", [], CertificateDcvMethod.Cname, null, null, TestMoments.Seeded);
        order.RecordPlaced(IssuedRef, CertificateOrderStatus.Pending, [], TestMoments.Seeded, TestMoments.Seeded);
        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "01", TestMoments.Seeded, TestMoments.Seeded.AddYears(1), TestMoments.Seeded);
        context.CertificateOrders.Add(order);
        await context.SaveChangesAsync(CancellationToken.None);

        return (service.Id, client.Id);
    }

    /// <summary>Generates a real CSR for example.com signed with a given digest.</summary>
    /// <param name="hash">The digest of the signature.</param>
    /// <returns>The PEM text.</returns>
    private static string Csr(HashAlgorithmName hash)
    {
        using var rsa = RSA.Create(2048);
        return new CertificateRequest("CN=example.com", rsa, hash, RSASignaturePadding.Pkcs1).CreateSigningRequestPem();
    }

    /// <summary>Serves every server with the recording gateway.</summary>
    /// <param name="gateway">The gateway.</param>
    private sealed class RecordingGatewayFactory(RecordingCertificateGateway gateway) : ICertificateGatewayFactory
    {
        /// <inheritdoc />
        public Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyCollection<string>>([TestPanelModules.Primary]);

        /// <inheritdoc />
        public bool IsCertificateServer(ServerConnectionDto server) => true;

        /// <inheritdoc />
        public ICertificateGateway CreateFor(ServerConnectionDto server) => gateway;

        /// <inheritdoc />
        public bool CanRevoke(ServerConnectionDto server) => true;
    }

    /// <summary>A certificate gateway that records renewals and answers a pending order, or refuses with a code.</summary>
    private sealed class RecordingCertificateGateway : ICertificateGateway
    {
        /// <summary>Gets the previous references every renewal was placed for.</summary>
        public List<string> Renewals { get; } = [];

        /// <summary>Gets or sets the code a renewal is refused with, or <see langword="null"/> to accept it.</summary>
        public string? RefuseWith { get; set; }

        /// <inheritdoc />
        public Task<IReadOnlyList<CertificateProductDto>> ListProductsAsync(CancellationToken ct) => throw new NotSupportedException();

        /// <inheritdoc />
        public Task<CertificateOrderStateDto?> OrderAsync(CertificateOrderRequest req, CancellationToken ct) => throw new NotSupportedException();

        /// <inheritdoc />
        public Task<CertificateOrderStateDto?> FindOrderAsync(string serviceReference, CancellationToken ct) =>
            Task.FromResult<CertificateOrderStateDto?>(null);

        /// <inheritdoc />
        public Task<CertificateOrderStateDto> GetStatusAsync(int serviceId, string provisioningRef, CancellationToken ct) =>
            throw new NotSupportedException();

        /// <inheritdoc />
        public Task<IssuedCertificateDto> DownloadAsync(int serviceId, string provisioningRef, CancellationToken ct) =>
            throw new NotSupportedException();

        /// <inheritdoc />
        public Task<CertificateOrderStateDto> ReissueAsync(CertificateReissueRequest req, CancellationToken ct) => throw new NotSupportedException();

        /// <inheritdoc />
        public Task<CertificateOrderStateDto?> RenewAsync(CertificateOrderRequest req, string previousProvisioningRef, CancellationToken ct)
        {
            lock (Renewals)
            {
                Renewals.Add(previousProvisioningRef);
            }

            if (RefuseWith is { } code)
            {
                throw new DomainRuleException(code, "Refused by the test authority.");
            }

            return Task.FromResult<CertificateOrderStateDto?>(new CertificateOrderStateDto("ord-2", CertificateOrderStatus.Pending, [], null));
        }

        /// <inheritdoc />
        public Task CancelAsync(int serviceId, string provisioningRef, string reason, CancellationToken ct) => throw new NotSupportedException();

        /// <inheritdoc />
        public Task RevokeAsync(int serviceId, string provisioningRef, string reason, CancellationToken ct) => throw new NotSupportedException();
    }
}
