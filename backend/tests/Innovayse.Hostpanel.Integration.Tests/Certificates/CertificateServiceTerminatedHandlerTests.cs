using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Certificates.Common;
using Innovayse.Hostpanel.Application.Certificates.Events;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Certificates.Enums;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Provisioning.Events;
using Innovayse.Hostpanel.Domain.Servers;
using Innovayse.Hostpanel.Domain.Services;
using Innovayse.Hostpanel.Shared.Settings;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Integration.Tests.Certificates;

/// <summary>
/// <c>CertificateServiceTerminatedHandler</c> against Postgres with a recording certificate gateway: an issued certificate, and one
/// whose renewal still waits for the client's request, are revoked only when the revoke setting is on, and the waiting renewal is
/// withdrawn either way.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class CertificateServiceTerminatedHandlerTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The authority's reference of the issued order every test starts from.</summary>
    private const string IssuedRef = "ord-1";

    /// <summary>A renewal waiting for a request is withdrawn and, with revoke on, the certificate it renews is revoked.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AwaitingRenewal_RevokeOn_WithdrawsAndRevokesAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host, awaitRenewal: true);

        await TerminateAsync(host, serviceId, revokeOnTermination: true);

        gateway.Revoked.Should().Equal(IssuedRef);
        gateway.Cancelled.Should().BeEmpty();
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Revoked);
        order.ProvisioningRef.Should().Be(IssuedRef);
        order.PreviousProvisioningRef.Should().BeNull();
    }

    /// <summary>A renewal waiting for a request is withdrawn and, with revoke off, the certificate it renews stays issued.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AwaitingRenewal_RevokeOff_WithdrawsAndKeepsIssuedAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host, awaitRenewal: true);

        await TerminateAsync(host, serviceId, revokeOnTermination: false);

        gateway.Revoked.Should().BeEmpty();
        gateway.Cancelled.Should().BeEmpty();
        var order = await ReloadAsync(host, serviceId);
        order.Status.Should().Be(CertificateOrderStatus.Issued);
        order.ProvisioningRef.Should().Be(IssuedRef);
        order.PreviousProvisioningRef.Should().BeNull();
        order.HasCertificate.Should().BeTrue();
    }

    /// <summary>An issued certificate is revoked when revoke is on.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Issued_RevokeOn_RevokesAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host, awaitRenewal: false);

        await TerminateAsync(host, serviceId, revokeOnTermination: true);

        gateway.Revoked.Should().Equal(IssuedRef);
        (await ReloadAsync(host, serviceId)).Status.Should().Be(CertificateOrderStatus.Revoked);
    }

    /// <summary>An issued certificate is left issued when revoke is off.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Issued_RevokeOff_KeepsIssuedAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host, awaitRenewal: false);

        await TerminateAsync(host, serviceId, revokeOnTermination: false);

        gateway.Revoked.Should().BeEmpty();
        gateway.Cancelled.Should().BeEmpty();
        (await ReloadAsync(host, serviceId)).Status.Should().Be(CertificateOrderStatus.Issued);
    }

    /// <summary>A certificate whose reissue is in progress is still issued, so revoke on revokes it.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Reissuing_RevokeOn_RevokesAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host, awaitRenewal: false, reissuing: true);

        await TerminateAsync(host, serviceId, revokeOnTermination: true);

        gateway.Revoked.Should().Equal(IssuedRef);
        gateway.Cancelled.Should().BeEmpty();
        (await ReloadAsync(host, serviceId)).Status.Should().Be(CertificateOrderStatus.Revoked);
    }

    /// <summary>A certificate whose reissue is in progress is neither revoked nor cancelled when revoke is off.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Reissuing_RevokeOff_LeavesItAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway);
        var serviceId = await SeedIssuedAsync(host, awaitRenewal: false, reissuing: true);

        await TerminateAsync(host, serviceId, revokeOnTermination: false);

        gateway.Revoked.Should().BeEmpty();
        gateway.Cancelled.Should().BeEmpty();
        (await ReloadAsync(host, serviceId)).Status.Should().Be(CertificateOrderStatus.Reissuing);
    }

    /// <summary>
    /// An issued certificate on an authority whose plugin does not declare revoke is never revoked, even with revoke on: a
    /// termination only ever cancels there, and nothing is cancelled for an issued certificate.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Issued_RevokeOn_PluginWithoutRevoke_KeepsIssuedAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway, canRevoke: false);
        var serviceId = await SeedIssuedAsync(host, awaitRenewal: false);

        await TerminateAsync(host, serviceId, revokeOnTermination: true);

        gateway.Revoked.Should().BeEmpty();
        gateway.Cancelled.Should().BeEmpty();
        (await ReloadAsync(host, serviceId)).Status.Should().Be(CertificateOrderStatus.Issued);
    }

    /// <summary>The staff revoke refuses an authority whose plugin does not declare revoke, and the authority is never asked.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task Retirement_Revoke_PluginWithoutRevoke_IsRefusedAsync()
    {
        var gateway = new RecordingCertificateGateway();
        var host = Host(gateway, canRevoke: false);
        var serviceId = await SeedIssuedAsync(host, awaitRenewal: false);

        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        var order = await context.CertificateOrders.SingleAsync(o => o.ServiceId == serviceId);
        var retirement = scope.ServiceProvider.GetRequiredService<CertificateRetirement>();
        var server = new ServerConnectionDto(order.ServerId, "ca", TestPanelModules.Primary, "ca.example.com", null, null);

        var result = await retirement.RevokeAsync(order, server, "test", CancellationToken.None);

        result.ErrorCode.Should().Be(HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED);
        gateway.Revoked.Should().BeEmpty();
    }

    /// <summary>Builds a host whose certificate plugin is the recording gateway.</summary>
    /// <param name="gateway">The gateway.</param>
    /// <param name="canRevoke">Whether the plugin declares revoke.</param>
    /// <returns>The host.</returns>
    private WebApplicationFactory<Program> Host(RecordingCertificateGateway gateway, bool canRevoke = true) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICertificateGatewayFactory>();
            services.AddSingleton<ICertificateGatewayFactory>(new RecordingGatewayFactory(gateway, canRevoke));
        }));

    /// <summary>Runs the handler on the termination of a service, with the configured revoke default given.</summary>
    /// <param name="host">The host.</param>
    /// <param name="serviceId">The terminated service.</param>
    /// <param name="revokeOnTermination">Whether termination revokes an issued certificate; the stored setting is empty.</param>
    /// <returns>A task.</returns>
    private static async Task TerminateAsync(WebApplicationFactory<Program> host, int serviceId, bool revokeOnTermination)
    {
        using var scope = host.Services.CreateScope();
        var handler = ActivatorUtilities.CreateInstance<CertificateServiceTerminatedHandler>(
            scope.ServiceProvider, Options.Create(new CertificateOptions { RevokeOnTermination = revokeOnTermination }));
        await handler.HandleAsync(new ServiceTerminatedEvent(serviceId, 1, "test", TestMoments.Seeded), CancellationToken.None);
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

    /// <summary>Seeds a client, an SSL product, an authority account and an active service with an issued certificate.</summary>
    /// <param name="host">The host.</param>
    /// <param name="awaitRenewal">Whether a renewal of the certificate waits for the client's new request.</param>
    /// <param name="reissuing">Whether a reissue of the certificate is in progress.</param>
    /// <returns>The service.</returns>
    private static async Task<int> SeedIssuedAsync(WebApplicationFactory<Program> host, bool awaitRenewal, bool reissuing = false)
    {
        using var scope = host.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();

        var client = Client.Create($"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded);
        context.Clients.Add(client);
        var group = ProductGroup.Create($"certificate-terminate-{Guid.NewGuid():N}", null);
        context.ProductGroups.Add(group);
        var server = Server.Create(new ServerDetails(
            Name: $"ca-{Guid.NewGuid():N}",
            Hostname: "ca.example.test",
            IpAddress: "192.0.2.21",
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

        // Valid well past the moment the handler runs, so the withdrawn renewal leaves it issued rather than expired.
        var issuedAt = DateTimeOffset.UtcNow;
        var order = CertificateOrder.Create(service.Id, server.Id, "dv", 12, issuedAt);
        order.Submit("csr", "example.com", [], CertificateDcvMethod.Cname, null, null, issuedAt);
        order.RecordPlaced(IssuedRef, CertificateOrderStatus.Pending, [], issuedAt, issuedAt);
        order.RecordIssued("-----BEGIN CERTIFICATE-----", string.Empty, "01", issuedAt, issuedAt.AddYears(1), issuedAt);
        if (awaitRenewal)
        {
            order.AwaitRenewalRequest(issuedAt);
        }

        if (reissuing)
        {
            order.ClaimReissue(
                new CertificateRequestDetails("csr-2", "example.com", [], CertificateDcvMethod.Cname, null, null), issuedAt.AddMinutes(10), issuedAt);
        }

        context.CertificateOrders.Add(order);
        await context.SaveChangesAsync(CancellationToken.None);

        return service.Id;
    }

    /// <summary>Serves every server with the recording gateway.</summary>
    /// <param name="gateway">The gateway.</param>
    /// <param name="canRevoke">Whether the plugin declares revoke.</param>
    private sealed class RecordingGatewayFactory(RecordingCertificateGateway gateway, bool canRevoke) : ICertificateGatewayFactory
    {
        /// <inheritdoc />
        public Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyCollection<string>>([TestPanelModules.Primary]);

        /// <inheritdoc />
        public bool IsCertificateServer(ServerConnectionDto server) => true;

        /// <inheritdoc />
        public ICertificateGateway CreateFor(ServerConnectionDto server) => gateway;

        /// <inheritdoc />
        public bool CanRevoke(ServerConnectionDto server) => canRevoke;
    }

    /// <summary>A certificate gateway that records cancels and revocations.</summary>
    private sealed class RecordingCertificateGateway : ICertificateGateway
    {
        /// <summary>Gets the references every revocation was made for.</summary>
        public List<string> Revoked { get; } = [];

        /// <summary>Gets the references every cancel was made for.</summary>
        public List<string> Cancelled { get; } = [];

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
        public Task<CertificateOrderStateDto?> RenewAsync(CertificateOrderRequest req, string previousProvisioningRef, CancellationToken ct) =>
            throw new NotSupportedException();

        /// <inheritdoc />
        public Task CancelAsync(int serviceId, string provisioningRef, string reason, CancellationToken ct)
        {
            lock (Cancelled)
            {
                Cancelled.Add(provisioningRef);
            }

            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task RevokeAsync(int serviceId, string provisioningRef, string reason, CancellationToken ct)
        {
            lock (Revoked)
            {
                Revoked.Add(provisioningRef);
            }

            return Task.CompletedTask;
        }
    }
}
