using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Orders.Commands.FulfillOrderLines;
using Innovayse.Hostpanel.Application.Orders.Common;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Domains;
using Innovayse.Hostpanel.Domain.Domains.Enums;
using Innovayse.Hostpanel.Domain.Orders;
using Innovayse.Hostpanel.Domain.Orders.Enums;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Orders;

/// <summary>
/// The administrative, technical and financial contacts an order names: kept with an order that creates a domain, sent to the
/// registrar where the person agreed, stored on the created domain and listed in the client data export.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class OrderDomainContactsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Builds one role's body.</summary>
    /// <param name="firstName">The first name.</param>
    /// <param name="share">Whether the person agreed to be sent to the registrar.</param>
    /// <param name="phone">The phone number as typed.</param>
    /// <returns>The body.</returns>
    private static object Contact(string firstName, bool share, string phone = "+374 10 123456") => new
    {
        firstName,
        lastName = "Tester",
        phone,
        email = $"{firstName.ToLowerInvariant()}@example.com",
        shareWithRegistry = share,
        publishInWhois = !share,
    };

    /// <summary>Switches the bank transfer method on, so a checkout has a way to pay.</summary>
    /// <returns>A task that completes when it is on.</returns>
    private async Task EnableBankTransferAsync()
    {
        var admin = await DomainsTestSeeds.AdminClientAsync(factory);
        var enabled = await admin.PutAsJsonAsync(
            "/api/admin/integrations/bank-transfer",
            new { isEnabled = true, config = new Dictionary<string, string> { ["iban"] = BankTransferTestSeeds.Iban } });
        enabled.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    /// <summary>Places a guest order of one line.</summary>
    /// <param name="line">The line.</param>
    /// <param name="domainContacts">The contacts the order names.</param>
    /// <returns>The answer.</returns>
    private async Task<HttpResponseMessage> PlaceAsync(object line, object domainContacts)
    {
        return await factory.CreateClient().PostAsJsonAsync("/api/orders", new
        {
            firstName = "Ada",
            lastName = "Lovelace",
            email = $"guest-{Guid.NewGuid():N}@example.test",
            password = "Pass@123!",
            paymentMethod = "bank_transfer",
            currency = "USD",
            items = new[] { line },
            domainContacts,
        });
    }

    /// <summary>Reads the contacts stored with a placed order.</summary>
    /// <param name="response">The answer of the checkout.</param>
    /// <returns>The contacts by role.</returns>
    private async Task<Dictionary<DomainContactRole, OrderDomainContact>> StoredAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var orderId = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("orderId").GetInt32();
        using var scope = factory.Services.CreateScope();
        var order = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Orders
            .AsNoTracking().Include(o => o.DomainContacts).SingleAsync(o => o.Id == orderId);
        return order.DomainContacts.ToDictionary(c => c.Role);
    }

    /// <summary>A registration line's order keeps all three people with the phone number normalised and both answers.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PlaceOrder_WithADomainLine_KeepsTheContactsAsync()
    {
        await EnableBankTransferAsync();
        var productId = await OrdersTestSeeds.SeedDomainProductAsync(factory);
        var tld = DomainsTestSeeds.UniqueTld();
        await OrdersTestSeeds.SeedUsdTldAndRatesAsync(factory, tld, 10m);

        var response = await PlaceAsync(
            new
            {
                productId,
                billingCycle = nameof(BillingCycle.Annual),
                domain = $"contacts.{tld}",
                domainAction = nameof(DomainAction.Register),
                years = 1,
            },
            new { administrative = Contact("Ani", false), technical = Contact("Grace", true), financial = Contact("Tigran", false) });

        var stored = await StoredAsync(response);
        stored.Should().HaveCount(3);
        var technical = stored[DomainContactRole.Technical];
        (technical.FirstName, technical.Phone, technical.ShareWithRegistry, technical.PublishInWhois)
            .Should().Be(("Grace", "+37410123456", true, false));
        stored[DomainContactRole.Financial].ShareWithRegistry.Should().BeFalse();
        stored[DomainContactRole.Financial].PublishInWhois.Should().BeTrue();
    }

    /// <summary>An order that creates no domain keeps none of the people: nothing would ever use their details.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PlaceOrder_WithoutADomainLine_KeepsNoContactsAsync()
    {
        await EnableBankTransferAsync();
        int productId;
        using (var scope = factory.Services.CreateScope())
        {
            productId = await DomainsTestSeeds.SeedHostingProductAsync(scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>());
        }

        var response = await PlaceAsync(
            new { productId, billingCycle = nameof(BillingCycle.Monthly) },
            new { administrative = Contact("Ani", true), technical = Contact("Grace", true), financial = Contact("Tigran", true) });

        (await StoredAsync(response)).Should().BeEmpty();
    }

    /// <summary>A refused detail and a missing role are both named by their path, and nothing is ordered.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PlaceOrder_WithInvalidContacts_NamesTheFieldsAsync()
    {
        var response = await PlaceAsync(
            new { productId = 1, billingCycle = nameof(BillingCycle.Monthly) },
            new { administrative = Contact("Ani", false), technical = Contact("Grace", true, "010123456") });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ContactPersonTestBodies.ErrorFieldsAsync(response)).Should().Contain(["domaincontacts.technical.phone", "domaincontacts.financial"]);
    }

    /// <summary>
    /// Fulfilling a registration sends the registrar only the person who agreed, and stores all three on the new domain, the
    /// consent with the date it was stated at checkout and not the date of the fulfilment. The export lists them on the order.
    /// </summary>
    /// <param name="action">How the order brings the domain in.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(DomainAction.Register)]
    [InlineData(DomainAction.Transfer)]
    public async Task FulfillOrderLines_SendsWhoAgreedAndStoresAllAsync(DomainAction action)
    {
        var scenario = await DomainFieldsScenario.StartAsync(factory, _ => []);
        var name = scenario.NewDomainName();
        int orderId;
        int clientId;
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>();
            clientId = await DomainsTestSeeds.SeedClientAsync(context);
            var productId = await DomainsTestSeeds.SeedHostingProductAsync(context);
            var order = Order.Create($"ORD-{Guid.NewGuid():N}"[..12], clientId, "bank_transfer", null, "USD", TestMoments.Seeded);
            order.AddItem(
                productId, name, BillingCycle.Annual, 10m, 10m, domain: name, hostname: null, domainAction: action,
                eppCode: action == DomainAction.Transfer ? "auth-code-1" : null, years: 1);
            order.SetDomainContacts(
            [
                Assignment(DomainContactRole.Administrative, "Ani", share: false),
                Assignment(DomainContactRole.Technical, "Grace", share: true),
                Assignment(DomainContactRole.Financial, "Tigran", share: false),
            ]);
            context.Orders.Add(order);
            await context.SaveChangesAsync(CancellationToken.None);
            order.Accept(TestMoments.Seeded);
            await context.SaveChangesAsync(CancellationToken.None);
            orderId = order.Id;
        }

        using (var scope = scenario.Host.Services.CreateScope())
        {
            var fulfilled = await scope.ServiceProvider.GetRequiredService<IMessageBus>()
                .InvokeAsync<Result<OrderFulfillmentDto>>(new FulfillOrderLinesCommand(orderId));
            fulfilled.Value!.FailedLines.Should().BeEmpty();
        }

        var sent = action == DomainAction.Register
            ? scenario.Registrar.Registrations.Should().ContainSingle().Which.RoleContacts
            : scenario.Registrar.Transfers.Should().ContainSingle().Which.RoleContacts;
        sent.Technical!.FirstName.Should().Be("Grace");
        sent.Administrative.Should().BeNull();
        sent.Financial.Should().BeNull();

        using var readScope = factory.Services.CreateScope();
        var domain = await readScope.ServiceProvider.GetRequiredService<IHostpanelDbContext>().Domains
            .AsNoTracking().Include(d => d.RoleContacts).SingleAsync(d => d.Name == name);
        domain.RoleContacts.Should().HaveCount(3);
        domain.RoleContacts.Single(c => c.Role == DomainContactRole.Technical).ShareConsentAt.Should().Be(TestMoments.Seeded);
        domain.RoleContacts.Single(c => c.Role == DomainContactRole.Administrative).ShareConsentAt.Should().BeNull();

        var admin = await DomainsTestSeeds.AdminClientAsync(factory);
        var export = await admin.GetFromJsonAsync<JsonElement>($"/api/clients/{clientId}/export?fields=orders");
        export.GetProperty("orders")[0].GetProperty("domainContacts").EnumerateArray()
            .Select(c => c.GetProperty("firstName").GetString()).Should().Equal("Ani", "Grace", "Tigran");

        static DomainRoleAssignment Assignment(DomainContactRole role, string firstName, bool share) => new(
            role, new ContactPerson(firstName, "Tester", "+37410123456", $"{firstName.ToLowerInvariant()}@example.com"),
            new DomainRoleContactConsent(share, PublishInWhois: false, TestMoments.Seeded));
    }
}
