using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Certificates.Commands.ReissueMyCertificate;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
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
/// <c>ReissueMyCertificateHandler</c> and the background resolution of a reissue against Postgres with a scripted certificate
/// gateway: the claim moves the certificate to reissuing so a second reissue never reaches the authority, a refusal goes back to
/// issued, a lost answer stays reissuing, and the processor resolves an unanswered reissue by reading the order.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class ReissueMyCertificateHandlerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The authority's reference of the issued order every test starts from.</summary>
    private const string IssuedRef = "ord-1";

    /// <summary>The key of the issued certificate every test starts from.</summary>
    private static readonly RSA OldKey = RSA.Create(2048);

    /// <summary>The key a seeded reissue claim asks to be certified.</summary>
    private static readonly RSA ReissueKey = RSA.Create(2048);

    /// <summary>The CSR of the issued certificate every test starts from.</summary>
    private static readonly string OldCsr = Csr(OldKey, "old.example.com");

    /// <summary>The CSR a seeded reissue claim was sent with.</summary>
    private static readonly string PendingCsr = Csr(ReissueKey, "example.com");

    /// <summary>The product every test orders.</summary>
    private static readonly CertificateProductDto DvProduct =
        new("dv", "DV", CertificateValidationLevel.Domain, CertificateCoverage.Single, 0, [12], null, null);

    /// <summary>An accepted reissue reaches the authority once and records the new request as validating.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Accepted_RecordsReissueAsync()
    {
        var gateway = new ScriptedCertificateGateway();
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host);

        var result = await ReissueAsync(host, serviceId);

        result.IsSuccess.Should().BeTrue();
        gateway.Reissues.Should().Be(1);
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Validating);
        order.CommonName.Should().Be("example.com");
        order.HasCertificate.Should().BeTrue();
    }

    /// <summary>
    /// Two reissues sent at once reach the authority once: the one that saves its claim first calls the authority, the other is
    /// refused, whether it read before the claim (the concurrency token) or after it (the reissuing status).
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Concurrent_ReachesAuthorityOnceAsync()
    {
        var gateway = new ScriptedCertificateGateway { Hold = true };
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host);

        var first = Task.Run(() => ReissueAsync(host, serviceId));
        var second = Task.Run(() => ReissueAsync(host, serviceId));

        // One attempt holds the authority call open; the other must finish without reaching it.
        await gateway.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
        var refused = await Task.WhenAny(first, second).WaitAsync(TimeSpan.FromSeconds(30));
        (await refused).ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);

        var during = await ReloadAsync(host, serviceId);
        during.Status.Should().Be(CertificateOrderStatus.Reissuing);

        gateway.Release.SetResult();
        var results = await Task.WhenAll(first, second);

        gateway.Reissues.Should().Be(1);
        results.Count(r => r.IsSuccess).Should().Be(1);
        (await ReloadAsync(host, serviceId)).Status.Should().Be(CertificateOrderStatus.Validating);
    }

    /// <summary>A reissue sent while another is in progress is refused without reaching the authority.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task WhileReissuing_RefusedAsync()
    {
        var gateway = new ScriptedCertificateGateway();
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host, claim: DateTimeOffset.UtcNow.AddMinutes(10));

        var result = await ReissueAsync(host, serviceId);

        result.ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
        gateway.Reissues.Should().Be(0);
    }

    /// <summary>A coded refusal goes back to issued and answers the refusal.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Refused_BackToIssuedAsync()
    {
        var gateway = new ScriptedCertificateGateway { Failure = new DomainRuleException(HostpanelErrorCodes.PANEL_CSR_INVALID, "refused") };
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host);

        var result = await ReissueAsync(host, serviceId);

        result.ErrorCode.Should().Be(HostpanelErrorCodes.PANEL_CSR_INVALID);
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Issued);
        order.CsrPem.Should().Be(OldCsr);
        order.CommonName.Should().Be("old.example.com");
        order.PendingReissueRequest.Should().BeNull();
        order.FailureCode.Should().BeNull();
    }

    /// <summary>A lost answer stays reissuing, due for the background job, and a second reissue is still refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Unknown_StaysReissuingAsync()
    {
        var gateway = new ScriptedCertificateGateway { Failure = new TimeoutException("lost") };
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host);

        var result = await ReissueAsync(host, serviceId);

        result.ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_CERTIFICATE_UPSTREAM_FAILED);
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Reissuing);
        order.NextCheckAt.Should().NotBeNull();

        // The new request was saved with the claim, before the authority was called; the recorded one is unchanged until it resolves.
        order.CommonName.Should().Be("old.example.com");
        order.PendingReissueRequest.Should().NotBeNull();
        order.PendingReissueRequest!.CommonName.Should().Be("example.com");
        order.PendingReissueRequest.CsrPem.Should().Contain("CERTIFICATE REQUEST");

        (await ReissueAsync(host, serviceId)).ErrorCode.Should().Be(HostpanelErrorCodes.CERTIFICATE_ORDER_STATE_INVALID);
        gateway.Reissues.Should().Be(1);
    }

    /// <summary>
    /// The background job resolves a due unanswered reissue the authority took as validating, without reissuing again; the
    /// reissue's request stays pending until a certificate shows which request it certifies, and is applied once one certifies it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Resolve_Validating_KeepsPendingUntilIssuedAsync()
    {
        var gateway = new ScriptedCertificateGateway
        {
            StatusAnswer = new CertificateOrderStateDto("ord-2", CertificateOrderStatus.Validating, [], null),
            CertificateAnswer = Certificate(ReissueKey, "example.com"),
        };
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host, claim: DateTimeOffset.UtcNow.AddMinutes(-1));

        var result = await RefreshAsync(host, serviceId);

        result.IsSuccess.Should().BeTrue();
        gateway.Reissues.Should().Be(0);
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Validating);
        order.ProvisioningRef.Should().Be("ord-2");
        order.CsrPem.Should().Be(OldCsr);
        order.PendingReissueRequest!.CsrPem.Should().Be(PendingCsr);

        gateway.StatusAnswer = new CertificateOrderStateDto("ord-2", CertificateOrderStatus.Issued, [], null);
        (await RefreshAsync(host, serviceId)).IsSuccess.Should().BeTrue();

        order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Issued);
        order.CsrPem.Should().Be(PendingCsr);
        order.CommonName.Should().Be("example.com");
        order.PendingReissueRequest.Should().BeNull();
    }

    /// <summary>
    /// A due unanswered reissue reported issued with a certificate of the reissue's key was reissued: the certificate is stored
    /// and the reissue's request becomes the certificate's.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Resolve_Issued_ReissuedKey_AppliesPendingRequestAsync()
    {
        var gateway = new ScriptedCertificateGateway
        {
            StatusAnswer = new CertificateOrderStateDto(IssuedRef, CertificateOrderStatus.Issued, [], null),
            CertificateAnswer = Certificate(ReissueKey, "example.com"),
        };
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host, claim: DateTimeOffset.UtcNow.AddMinutes(-1));

        var result = await RefreshAsync(host, serviceId);

        result.IsSuccess.Should().BeTrue();
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Issued);
        order.SerialNumber.Should().Be("02");
        order.CsrPem.Should().Be(PendingCsr);
        order.CommonName.Should().Be("example.com");
        order.PendingReissueRequest.Should().BeNull();
    }

    /// <summary>
    /// A due unanswered reissue reported issued with a certificate of the old key never reached the authority: the certificate
    /// is stored, the old request stays, and the reissue's request is discarded.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Resolve_Issued_OldKey_KeepsOldRequestAsync()
    {
        var gateway = new ScriptedCertificateGateway
        {
            StatusAnswer = new CertificateOrderStateDto(IssuedRef, CertificateOrderStatus.Issued, [], null),
            CertificateAnswer = Certificate(OldKey, "old.example.com"),
        };
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host, claim: DateTimeOffset.UtcNow.AddMinutes(-1));

        var result = await RefreshAsync(host, serviceId);

        result.IsSuccess.Should().BeTrue();
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Issued);
        order.SerialNumber.Should().Be("02");
        order.CsrPem.Should().Be(OldCsr);
        order.CommonName.Should().Be("old.example.com");
        order.PendingReissueRequest.Should().BeNull();
    }

    /// <summary>A reissue still inside its claim is left to its own attempt: the authority is not read.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Resolve_InsideClaim_LeftAloneAsync()
    {
        var gateway = new ScriptedCertificateGateway { StatusAnswer = new CertificateOrderStateDto("ord-2", CertificateOrderStatus.Validating, [], null) };
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host, claim: DateTimeOffset.UtcNow.AddMinutes(10));

        var result = await RefreshAsync(host, serviceId);

        result.IsSuccess.Should().BeTrue();
        gateway.StatusReads.Should().Be(0);
        (await ReloadAsync(host, serviceId)).Status.Should().Be(CertificateOrderStatus.Reissuing);
    }

    /// <summary>Builds a host whose certificate plugin is the scripted gateway and whose caller owns every service.</summary>
    /// <param name="gateway">The gateway.</param>
    /// <returns>The host.</returns>
    private WebApplicationFactory<Program> Host(ScriptedCertificateGateway gateway) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICertificateGatewayFactory>();
            services.AddSingleton<ICertificateGatewayFactory>(new ScriptedGatewayFactory(gateway));
            services.RemoveAll<IServiceOwnership>();
            services.AddScoped<IServiceOwnership, OwnsEveryService>();
        }));

    /// <summary>Sends a reissue with a fresh CSR for <c>example.com</c>, in a scope of its own.</summary>
    /// <param name="host">The host.</param>
    /// <param name="serviceId">The service.</param>
    /// <returns>The handler's answer.</returns>
    private static async Task<Result<CertificateDetailsDto>> ReissueAsync(WebApplicationFactory<Program> host, int serviceId)
    {
        using var scope = host.Services.CreateScope();
        var handler = ActivatorUtilities.CreateInstance<ReissueMyCertificateHandler>(scope.ServiceProvider);
        return await handler.HandleAsync(
            new ReissueMyCertificateCommand(serviceId, Csr("example.com"), [], CertificateDcvMethod.Cname, null), CancellationToken.None);
    }

    /// <summary>Runs the background job's refresh of one certificate, in a scope of its own.</summary>
    /// <param name="host">The host.</param>
    /// <param name="serviceId">The service.</param>
    /// <returns>The processor's answer.</returns>
    private static async Task<Result> RefreshAsync(WebApplicationFactory<Program> host, int serviceId)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var order = await context.CertificateOrders.SingleAsync(o => o.ServiceId == serviceId);
        var processor = scope.ServiceProvider.GetRequiredService<CertificateOrderProcessor>();
        var server = new ServerConnectionDto(order.ServerId, "ca", TestPanelModules.Primary, "ca.example.com", null, null);
        return await processor.RefreshAsync(order, 1, server, CancellationToken.None);
    }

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

    /// <summary>Builds a CSR with a fresh 2048 bit RSA key.</summary>
    /// <param name="commonName">The common name.</param>
    /// <returns>The PEM text.</returns>
    private static string Csr(string commonName)
    {
        using var key = RSA.Create(2048);
        return Csr(key, commonName);
    }

    /// <summary>Builds a CSR for a key.</summary>
    /// <param name="key">The key.</param>
    /// <param name="commonName">The common name.</param>
    /// <returns>The PEM text.</returns>
    private static string Csr(RSA key, string commonName) =>
        new CertificateRequest("CN=" + commonName, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1).CreateSigningRequestPem();

    /// <summary>Builds a self-signed certificate for a key, standing in for the one an authority issues.</summary>
    /// <param name="key">The certified key.</param>
    /// <param name="commonName">The common name.</param>
    /// <returns>The certificate in PEM form, without its key.</returns>
    private static string Certificate(RSA key, string commonName)
    {
        var request = new CertificateRequest("CN=" + commonName, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
        return certificate.ExportCertificatePem();
    }

    /// <summary>Seeds a client, an SSL product, an authority account and an active service with an issued certificate.</summary>
    /// <param name="host">The host.</param>
    /// <param name="claim">When set, a reissue is already claimed and due at this moment.</param>
    /// <returns>The service.</returns>
    private static async Task<int> SeedIssuedAsync(WebApplicationFactory<Program> host, DateTimeOffset? claim = null)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();

        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        context.Clients.Add(client);
        var group = ProductGroup.Create($"certificate-reissue-{Guid.NewGuid():N}", null);
        context.ProductGroups.Add(group);
        var server = Server.Create(new ServerDetails(
            Name: $"ca-{Guid.NewGuid():N}",
            Hostname: "ca.example.test",
            IpAddress: "192.0.2.22",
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

        var issuedAt = DateTimeOffset.UtcNow.AddMinutes(-30);
        var order = CertificateOrder.Create(service.Id, server.Id, DvProduct.Id, 12, issuedAt);
        order.Submit(OldCsr, "old.example.com", [], CertificateDcvMethod.Cname, null, null, issuedAt);
        order.RecordPlaced(IssuedRef, CertificateOrderStatus.Pending, [], issuedAt, issuedAt);
        order.RecordIssued(Certificate(OldKey, "old.example.com"), string.Empty, "01", issuedAt, issuedAt.AddYears(1), issuedAt);
        if (claim is { } retryAt)
        {
            order.ClaimReissue(
                new CertificateRequestDetails(PendingCsr, "example.com", [], CertificateDcvMethod.Cname, null, null), retryAt, issuedAt);
        }

        context.CertificateOrders.Add(order);
        await context.SaveChangesAsync(CancellationToken.None);

        return service.Id;
    }

    /// <summary>A caller that owns every service, so the test drives the reissue rules rather than the ownership rule.</summary>
    private sealed class OwnsEveryService : IServiceOwnership
    {
        /// <inheritdoc />
        public Task<Result> RequireOwnedByCallerAsync(int serviceId, CancellationToken ct) => Task.FromResult(Result.Success());

        /// <inheritdoc />
        /// <remarks>The reissue reads ownership only; a call here means the handler changed and this fake must follow.</remarks>
        public Task<Result<int>> GetOwnedProductIdAsync(int serviceId, CancellationToken ct) =>
            throw new NotSupportedException("The reissue handler does not read the owned product.");
    }

    /// <summary>Serves every server with the scripted gateway.</summary>
    /// <param name="gateway">The gateway.</param>
    private sealed class ScriptedGatewayFactory(ScriptedCertificateGateway gateway) : ICertificateGatewayFactory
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

    /// <summary>A certificate gateway that counts reissues and answers what the test scripts.</summary>
    private sealed class ScriptedCertificateGateway : ICertificateGateway
    {
        /// <summary>The number of reissues that reached the authority; backing field of <see cref="Reissues"/>.</summary>
        private int _reissues;

        /// <summary>The number of status reads; backing field of <see cref="StatusReads"/>.</summary>
        private int _statusReads;

        /// <summary>Gets or sets whether a reissue waits for <see cref="Release"/> before it answers.</summary>
        public bool Hold { get; init; }

        /// <summary>Gets the signal that a reissue reached the authority.</summary>
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Gets the signal that lets a held reissue answer.</summary>
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Gets or sets what a reissue throws instead of answering, or <see langword="null"/>.</summary>
        public Exception? Failure { get; init; }

        /// <summary>Gets or sets what a status read answers.</summary>
        public CertificateOrderStateDto? StatusAnswer { get; set; }

        /// <summary>Gets or sets the leaf certificate a download answers.</summary>
        public string CertificateAnswer { get; init; } = "-----BEGIN CERTIFICATE-----";

        /// <summary>Gets the number of reissues that reached the authority.</summary>
        public int Reissues => Volatile.Read(ref _reissues);

        /// <summary>Gets the number of status reads.</summary>
        public int StatusReads => Volatile.Read(ref _statusReads);

        /// <inheritdoc />
        public Task<IReadOnlyList<CertificateProductDto>> ListProductsAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CertificateProductDto>>([DvProduct]);

        /// <inheritdoc />
        public Task<CertificateOrderStateDto?> OrderAsync(CertificateOrderRequest req, CancellationToken ct) => throw new NotSupportedException();

        /// <inheritdoc />
        public Task<CertificateOrderStateDto?> FindOrderAsync(string serviceReference, CancellationToken ct) =>
            Task.FromResult<CertificateOrderStateDto?>(null);

        /// <inheritdoc />
        public Task<CertificateOrderStateDto> GetStatusAsync(int serviceId, string provisioningRef, CancellationToken ct)
        {
            Interlocked.Increment(ref _statusReads);
            return Task.FromResult(StatusAnswer ?? throw new NotSupportedException());
        }

        /// <inheritdoc />
        public Task<IssuedCertificateDto> DownloadAsync(int serviceId, string provisioningRef, CancellationToken ct) =>
            Task.FromResult(new IssuedCertificateDto(
                CertificateAnswer, string.Empty, "02", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddYears(1)));

        /// <inheritdoc />
        public async Task<CertificateOrderStateDto> ReissueAsync(CertificateReissueRequest req, CancellationToken ct)
        {
            Interlocked.Increment(ref _reissues);
            Entered.TrySetResult();
            if (Hold)
            {
                await Release.Task.WaitAsync(ct);
            }

            if (Failure is not null)
            {
                throw Failure;
            }

            return new CertificateOrderStateDto(IssuedRef, CertificateOrderStatus.Validating, [], null);
        }

        /// <inheritdoc />
        public Task<CertificateOrderStateDto?> RenewAsync(CertificateOrderRequest req, string previousProvisioningRef, CancellationToken ct) =>
            throw new NotSupportedException();

        /// <inheritdoc />
        public Task CancelAsync(int serviceId, string provisioningRef, string reason, CancellationToken ct) => throw new NotSupportedException();

        /// <inheritdoc />
        public Task RevokeAsync(int serviceId, string provisioningRef, string reason, CancellationToken ct) => throw new NotSupportedException();
    }
}
