using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Domain.Products;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Orders;

/// <summary>
/// <c>POST /api/orders</c> with configurable product options, against Postgres: the answers are checked against the
/// product's groups, priced, kept on the order line and billed as lines of their own; a required group left unanswered
/// refuses the order before anything is created.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PlaceOrderOptionsTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>Shared test password for every guest.</summary>
    private const string TestPassword = "Pass@123!";

    /// <summary>The USD monthly price of the seeded product.</summary>
    private const decimal UsdMonthly = 19.99m;

    /// <summary>
    /// A dropdown answered with a fixed-price option with a setup fee and a quantity group answered with two units: the
    /// invoice shows the product and every charge apart, the line's amounts include the options, and the choices are
    /// stored on the line.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckoutWithOptions_ItemisesTheInvoiceAndStoresTheChoices()
    {
        await EnableBankTransferAsync();
        var seeded = await SeedProductWithOptionsAsync();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/orders", GuestOrder(
            seeded.ProductId,
            new object[]
            {
                new { groupId = seeded.OsGroupId, optionId = seeded.LinuxOptionId },
                new { groupId = seeded.IpGroupId, quantity = 2 },
            }));

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("total").GetDecimal().Should().Be(UsdMonthly + 2m + 5m + 3m);
        var orderId = body.RootElement.GetProperty("orderId").GetInt32();
        var invoiceId = body.RootElement.GetProperty("invoiceId").GetInt32();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await db.Invoices.AsNoTracking().Include(i => i.Items).SingleAsync(i => i.Id == invoiceId);
        invoice.Items.Select(i => i.UnitPrice).Should().BeEquivalentTo(new[] { UsdMonthly, 2m, 5m, 3m });
        invoice.Items.Count(i => i.ProductSnapshot != null).Should().Be(1);

        var order = await db.Orders.AsNoTracking()
            .Include(o => o.Items).ThenInclude(i => i.Options)
            .SingleAsync(o => o.Id == orderId);
        var line = order.Items.Should().ContainSingle().Subject;
        line.RecurringAmount.Should().Be(UsdMonthly + 2m + 3m);
        line.FirstPaymentAmount.Should().Be(UsdMonthly + 2m + 5m + 3m);
        line.Options.Select(o => (o.GroupName, o.Quantity)).Should().BeEquivalentTo(new[] { ("Operating system", 1), ("Extra IPs", 2) });
    }

    /// <summary>A product with a required group cannot be ordered without answering it, and nothing is created.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckoutWithoutARequiredOption_IsRefusedAndCreatesNothing()
    {
        await EnableBankTransferAsync();
        var seeded = await SeedProductWithOptionsAsync();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/orders", GuestOrder(seeded.ProductId, Array.Empty<object>()));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("type").GetString().Should().Be(HostpanelErrorCodes.PRODUCT_OPTION_ANSWER_INVALID);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Orders.AsNoTracking().AnyAsync(o => o.Items.Any(i => i.ProductId == seeded.ProductId))).Should().BeFalse();
    }

    /// <summary>An answer naming an option of another group is refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task CheckoutWithAForeignOption_IsRefused()
    {
        await EnableBankTransferAsync();
        var seeded = await SeedProductWithOptionsAsync();

        var response = await factory.CreateClient().PostAsJsonAsync("/api/orders", GuestOrder(
            seeded.ProductId,
            new object[] { new { groupId = seeded.OsGroupId, optionId = seeded.IpOptionId } }));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("type").GetString().Should().Be(HostpanelErrorCodes.PRODUCT_OPTION_ANSWER_INVALID);
    }

    /// <summary>Switches the bank-transfer integration on through the real admin endpoint.</summary>
    /// <returns>A task that completes once the switch is on.</returns>
    private async Task EnableBankTransferAsync()
    {
        var admin = factory.CreateClient();
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await factory.GetAdminTokenAsync());
        var response = await admin.PutAsJsonAsync(
            "/api/admin/integrations/bank-transfer",
            new { isEnabled = true, config = new Dictionary<string, string> { ["iban"] = BankTransferTestSeeds.Iban } });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    /// <summary>
    /// Seeds an active product priced in USD with a required "Operating system" dropdown (Linux: +$2/month, $5 setup)
    /// and an optional "Extra IPs" quantity group from 0 to 4 (+$1.50/month each).
    /// </summary>
    /// <returns>The ids the tests answer with.</returns>
    private async Task<SeededOptions> SeedProductWithOptionsAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var group = ProductGroup.Create($"place-order-options-{Guid.NewGuid():N}", null);
        db.ProductGroups.Add(group);
        await db.SaveChangesAsync();

        var product = Product.Create(
            group.Id, "Configurable VPS", null, null, null, null, ProductType.SharedHosting, 0m, 0m, TestMoments.Seeded);
        product.SetPrice("USD", BillingCycle.Monthly, UsdMonthly);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        var os = ProductOptionGroup.Create(product.Id, "Operating system", ProductOptionType.Dropdown, true, 0, null, null);
        var linux = os.AddOption("Linux", 2m, ProductOptionPriceType.Fixed, 5m, 0);
        var ips = ProductOptionGroup.Create(product.Id, "Extra IPs", ProductOptionType.Quantity, false, 1, 0, 4);
        var ipv4 = ips.AddOption("IPv4", 1.5m, ProductOptionPriceType.Fixed, 0m, 0);
        db.ProductOptionGroups.AddRange(os, ips);
        await db.SaveChangesAsync();

        return new SeededOptions(product.Id, os.Id, linux.Id, ips.Id, ipv4.Id);
    }

    /// <summary>Builds a guest checkout of one monthly line with the given option answers.</summary>
    /// <param name="productId">The product ordered.</param>
    /// <param name="options">The answers, as the portal sends them.</param>
    /// <returns>The request body.</returns>
    private static object GuestOrder(int productId, object[] options) => new
    {
        firstName = "Ada",
        lastName = "Lovelace",
        email = $"guest-{Guid.NewGuid():N}@example.test",
        password = TestPassword,
        paymentMethod = "bank_transfer",
        items = new[] { new { productId, billingCycle = nameof(BillingCycle.Monthly), options } },
    };

    /// <summary>The ids of the seeded product and its options.</summary>
    /// <param name="ProductId">The product.</param>
    /// <param name="OsGroupId">The required dropdown.</param>
    /// <param name="LinuxOptionId">The dropdown's Linux option.</param>
    /// <param name="IpGroupId">The optional quantity group.</param>
    /// <param name="IpOptionId">The quantity group's option.</param>
    private sealed record SeededOptions(int ProductId, int OsGroupId, int LinuxOptionId, int IpGroupId, int IpOptionId);
}
