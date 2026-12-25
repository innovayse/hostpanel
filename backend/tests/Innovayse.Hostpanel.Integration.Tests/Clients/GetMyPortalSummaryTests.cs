using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Domains.Enums;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Domain.Support.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Clients;

/// <summary>
/// <c>GET /api/clients/me/summary</c>: the counts behind the portal's bell and side menu, read for the
/// account the caller acts for, each section only when the caller's permissions cover it.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class GetMyPortalSummaryTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The path under test.</summary>
    private const string SummaryUrl = "/api/clients/me/summary";

    /// <summary>The owner gets every count: unpaid invoices, domains and only the tickets not closed.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task OwnerReadsEveryCountAsync()
    {
        var owner = await ClientsTestSeeds.RegisterClientAsync(factory, "summary-owner");
        await SeedAccountAsync(owner.ClientId);

        var response = await owner.Client.GetAsync(SummaryUrl);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("unpaidInvoices").GetInt32().Should().Be(1);
        body.GetProperty("domains").GetInt32().Should().Be(1);
        body.GetProperty("openTickets").GetInt32().Should().Be(1, "the closed ticket is not counted");
        body.GetProperty("services").GetInt32().Should().Be(0);
        body.GetProperty("servicesAwaitingSetup").GetInt32().Should().Be(0);
    }

    /// <summary>
    /// An invoice whose bank transfer the client has still to make is counted beside an unpaid one, so the bell and the
    /// side menu show the same number as the invoice list and the dashboard (#1686).
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CountsAnInvoiceAwaitingABankTransferAsync()
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        await BankTransferTestSeeds.EnableAsync(admin);
        var owner = await ClientsTestSeeds.RegisterClientAsync(factory, "summary-transfer");
        await BillingTestSeeds.CreateInvoiceAsync(admin, owner.ClientId, 10m);
        await BankTransferTestSeeds.PendingInvoiceAsync(admin, owner.Client, owner.ClientId);

        var body = await owner.Client.GetFromJsonAsync<JsonElement>(SummaryUrl);

        body.GetProperty("unpaidInvoices").GetInt32().Should().Be(2);
    }

    /// <summary>
    /// Only a domain inside the 45-day window counts as expiring: one already expired does too, while a domain
    /// with the year-one sentinel date or one further out does not. Only a Pending non-digital service awaits setup.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CountsExpiringDomainsAndServicesAwaitingSetupAsync()
    {
        var owner = await ClientsTestSeeds.RegisterClientAsync(factory, "summary-expiring");
        var now = DateTimeOffset.UtcNow;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            var expiries = new[] { now.AddDays(10), now.AddDays(40), now.AddDays(-5), new DateTimeOffset(2, 1, 1, 0, 0, 0, TimeSpan.Zero), now.AddDays(100) };
            foreach (var expiresAt in expiries)
            {
                context.Domains.Add(RegisteredDomain.Import(
                    owner.ClientId, $"summary-{Guid.NewGuid():N}.test", DomainStatus.Active, TestMoments.Seeded, expiresAt,
                    autoRenew: false, TestCurrencies.Base, registrar: null, registrarModule: null));
            }

            await context.SaveChangesAsync(CancellationToken.None);
        }

        await ServicesTestSeeds.SeedPendingServiceAsync(factory, owner.ClientId);
        await ServicesTestSeeds.SeedPendingServiceAsync(factory, owner.ClientId, productType: ProductType.Digital);

        var response = await owner.Client.GetAsync(SummaryUrl);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("domains").GetInt32().Should().Be(5);
        body.GetProperty("domainsExpiringSoon").GetInt32().Should().Be(3, "the 10 and 40 day domains and the expired one are inside the window");
        body.GetProperty("services").GetInt32().Should().Be(2);
        body.GetProperty("servicesAwaitingSetup").GetInt32().Should().Be(1, "the digital service needs no setup");
    }

    /// <summary>A linked user sees only the sections its permissions cover; the others answer null, not 0.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task LinkedUserSeesOnlyPermittedSectionsAsync()
    {
        var owner = await ClientsTestSeeds.RegisterClientAsync(factory, "summary-linked-owner");
        await SeedAccountAsync(owner.ClientId);
        var user = await ClientsTestSeeds.LinkedToAsync(factory, "summary-linked", owner.ClientId, ClientPermission.ViewDomains);

        var response = await user.GetAsync(SummaryUrl);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("domains").GetInt32().Should().Be(1);
        foreach (var hidden in new[] { "unpaidInvoices", "services", "servicesAwaitingSetup", "openTickets" })
        {
            body.GetProperty(hidden).ValueKind.Should().Be(JsonValueKind.Null, $"{hidden} is not the user's to see");
        }
    }

    /// <summary>
    /// A caller who holds the client role but whose account row is gone acts for no account and is told so;
    /// the row is deleted after registration, as in <c>GetMyProfileTests</c>, so the role stays behind.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CallerWithoutAnAccountIsNotFoundAsync()
    {
        var (client, clientId, _, _) = await ClientsTestSeeds.RegisterClientAsync(factory, "summary-orphaned");
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Clients.Where(c => c.Id == clientId).ExecuteDeleteAsync();
        }

        var response = await client.GetAsync(SummaryUrl);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        await ClientsTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.CLIENT_PROFILE_NOT_FOUND);
    }

    /// <summary>An anonymous caller is refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task AnonymousCallerIsRefusedAsync()
    {
        var response = await factory.CreateClient().GetAsync(SummaryUrl);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    /// <summary>Gives the account one unpaid invoice, one domain, one open and one closed ticket.</summary>
    /// <param name="clientId">The account to seed.</param>
    /// <returns>A task that completes once everything is saved.</returns>
    private async Task SeedAccountAsync(int clientId)
    {
        var admin = await BillingTestSeeds.AdminClientAsync(factory);
        await BillingTestSeeds.CreateInvoiceAsync(admin, clientId, 10m);

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
        await DomainsTestSeeds.SeedDomainAsync(context, clientId, $"summary-{Guid.NewGuid():N}.test", DomainStatus.Active, registrarModule: null);
        var departmentId = await SupportTestSeeds.SeedDepartmentAsync(context);
        await SupportTestSeeds.SeedTicketAsync(context, clientId, "Open one", departmentId, TicketPriority.Medium, TestMoments.Seeded);
        await SupportTestSeeds.SeedTicketAsync(context, clientId, "Closed one", departmentId, TicketPriority.Medium, TestMoments.Seeded, TicketStatus.Closed);
    }
}
