using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Application.IntegrationEvents.Contracts;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Infrastructure.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Integration.Tests.Common;

/// <summary>
/// The optional instance limits (<see cref="LimitsOptions"/>) on every path that creates a client or a product through the API:
/// an unset limit changes nothing, a limit that is reached refuses with its code and creates nothing (no account either), room
/// under the limit lets the create through, and parallel creates cannot both take the last place. The limit is set on the
/// running host's options and put back after each test, so the tests of this class run one after another on one host.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class InstanceLimitTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>With no limit set, an admin creates products and clients as before.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task NoLimitSet_AdminCreatesAProductAndAClient()
    {
        Limits().MaxClients.Should().BeNull();
        Limits().MaxProducts.Should().BeNull();
        var admin = await ProductsTestSeeds.AdminClientAsync(factory);

        (await CreateProductAsync(admin)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await CreateClientAsync(admin)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    /// <summary>A product create at the limit answers <c>INSTANCE_PRODUCT_LIMIT_REACHED</c> (409) and adds no row.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ProductLimitReached_AdminCreateIsRefusedAndAddsNothing()
    {
        var admin = await ProductsTestSeeds.AdminClientAsync(factory);
        var before = await CountProductsAsync();

        await WithLimitsAsync(o => o.MaxProducts = before, async () =>
        {
            var response = await CreateProductAsync(admin);

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            await ClientsTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.INSTANCE_PRODUCT_LIMIT_REACHED);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            body.RootElement.GetProperty("detail").GetString().Should().Contain("products");
            (await CountProductsAsync()).Should().Be(before);
        });
    }

    /// <summary>With room for exactly one more product, the first create passes and the next is refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ProductLimitWithRoomForOne_FirstCreateSucceedsSecondIsRefused()
    {
        var admin = await ProductsTestSeeds.AdminClientAsync(factory);
        var before = await CountProductsAsync();

        await WithLimitsAsync(o => o.MaxProducts = before + 1, async () =>
        {
            (await CreateProductAsync(admin)).StatusCode.Should().Be(HttpStatusCode.Created);

            var refused = await CreateProductAsync(admin);

            refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
            await ClientsTestSeeds.AssertCodeAsync(refused, HostpanelErrorCodes.INSTANCE_PRODUCT_LIMIT_REACHED);
            (await CountProductsAsync()).Should().Be(before + 1);
        });
    }

    /// <summary>The product limit is not asked of a client create, nor the client limit of a product create.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ProductLimitReached_DoesNotRefuseAClientCreate()
    {
        var admin = await ProductsTestSeeds.AdminClientAsync(factory);
        var products = await CountProductsAsync();
        var clients = await CountClientsAsync();

        await WithLimitsAsync(o => o.MaxProducts = products, async () =>
            (await CreateClientAsync(admin)).StatusCode.Should().Be(HttpStatusCode.Created));
        await WithLimitsAsync(o => o.MaxClients = clients + 1, async () =>
            (await CreateProductAsync(admin)).StatusCode.Should().Be(HttpStatusCode.Created));
    }

    /// <summary>Many parallel product creates with room for one: exactly one passes, the rest are refused, and the count ends at the limit.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ProductLimit_ParallelCreatesCannotBothTakeTheLastPlace()
    {
        var admin = await ProductsTestSeeds.AdminClientAsync(factory);
        var groupId = await ProductsTestSeeds.CreateGroupAsync(admin);
        var before = await CountProductsAsync();

        await WithLimitsAsync(o => o.MaxProducts = before + 1, async () =>
        {
            var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => CreateProductAsync(admin, groupId, $"Racer {i} {Guid.NewGuid():N}")));

            responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
            responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(5);
            (await CountProductsAsync()).Should().Be(before + 1);
        });
    }

    /// <summary>A client create by an admin at the limit answers <c>INSTANCE_CLIENT_LIMIT_REACHED</c> (409) and links nothing.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ClientLimitReached_AdminCreateIsRefusedAndAddsNothing()
    {
        var subject = await ClientsTestSeeds.CreateUnlinkedSubjectAsync(factory, "limit-admin-create");
        var admin = await ClientsTestSeeds.AdminClientAsync(factory);
        var before = await CountClientsAsync();

        await WithLimitsAsync(o => o.MaxClients = before, async () =>
        {
            var response = await admin.PostAsJsonAsync("/api/clients/admin", ClientsTestSeeds.AdminCreateBody(existingUserId: subject.UserId));

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            await ClientsTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.INSTANCE_CLIENT_LIMIT_REACHED);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            body.RootElement.GetProperty("detail").GetString().Should().Contain("clients");
            (await CountClientsAsync()).Should().Be(before);
        });
    }

    /// <summary>A client create that creates its own account is refused at the limit before the account exists.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ClientLimitReached_AdminCreateOfANewAccountLeavesNoAccountBehind()
    {
        var admin = await ClientsTestSeeds.AdminClientAsync(factory);
        var email = $"limit-new-{Guid.NewGuid():N}@example.test";
        var before = await CountClientsAsync();

        await WithLimitsAsync(o => o.MaxClients = before, async () =>
        {
            var response = await admin.PostAsJsonAsync("/api/clients/admin", NewAccountBody(email));

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            await ClientsTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.INSTANCE_CLIENT_LIMIT_REACHED);
            await AssertNoAccountAsync(email);
        });
    }

    /// <summary>With room for exactly one more client, the first create passes and the next is refused.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ClientLimitWithRoomForOne_FirstCreateSucceedsSecondIsRefused()
    {
        var admin = await ClientsTestSeeds.AdminClientAsync(factory);
        var before = await CountClientsAsync();

        await WithLimitsAsync(o => o.MaxClients = before + 1, async () =>
        {
            (await CreateClientAsync(admin)).StatusCode.Should().Be(HttpStatusCode.Created);

            var refused = await CreateClientAsync(admin);

            refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
            await ClientsTestSeeds.AssertCodeAsync(refused, HostpanelErrorCodes.INSTANCE_CLIENT_LIMIT_REACHED);
            (await CountClientsAsync()).Should().Be(before + 1);
        });
    }

    /// <summary>Many parallel client creates with room for one: exactly one passes, the rest are refused, and the count ends at the limit.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ClientLimit_ParallelCreatesCannotBothTakeTheLastPlace()
    {
        var admin = await ClientsTestSeeds.AdminClientAsync(factory);
        var before = await CountClientsAsync();

        await WithLimitsAsync(o => o.MaxClients = before + 1, async () =>
        {
            var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => CreateClientAsync(admin)));

            responses.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(1);
            responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).Should().Be(4);
            (await CountClientsAsync()).Should().Be(before + 1);
        });
    }

    /// <summary>A registration at the limit is refused before its account exists; under the limit it goes through.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ClientLimit_RegistrationIsRefusedAtTheLimitAndLeavesNoAccount()
    {
        var before = await CountClientsAsync();
        var refusedEmail = $"limit-register-{Guid.NewGuid():N}@example.test";

        await WithLimitsAsync(o => o.MaxClients = before, async () =>
        {
            var response = await factory.CreateClient().PostAsJsonAsync(
                "/api/auth/register", new { email = refusedEmail, password = AdminTestSeeds.TestPassword, firstName = "Late", lastName = "Comer" });

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            await ClientsTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.INSTANCE_CLIENT_LIMIT_REACHED);
            await AssertNoAccountAsync(refusedEmail);
        });

        await WithLimitsAsync(o => o.MaxClients = before + 1, async () =>
        {
            var accepted = await factory.CreateClient().PostAsJsonAsync(
                "/api/auth/register", new { email = $"limit-ok-{Guid.NewGuid():N}@example.test", password = AdminTestSeeds.TestPassword, firstName = "On", lastName = "Time" });

            accepted.StatusCode.Should().Be(HttpStatusCode.OK);
        });
    }

    /// <summary>
    /// A registered account whose client row would pass the limit (a registration that raced another past the early check)
    /// gets no client row, and one under the limit gets its row.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ClientLimit_RegisteredEventCreatesNoClientRowAtTheLimit()
    {
        var atLimit = await ClientsTestSeeds.CreateUnlinkedSubjectAsync(factory, "limit-event-full");
        var withRoom = await ClientsTestSeeds.CreateUnlinkedSubjectAsync(factory, "limit-event-room");
        var before = await CountClientsAsync();
        using var scope = factory.Services.CreateScope();

        await WithLimitsAsync(o => o.MaxClients = before, async () =>
        {
            await scope.ServiceProvider.PublishAndWaitAsync(new ClientRegisteredIntegrationEvent(atLimit.UserId, atLimit.Email, "Full", "House"));

            (await CountClientsAsync()).Should().Be(before);
        });

        await WithLimitsAsync(o => o.MaxClients = before + 1, async () =>
        {
            await scope.ServiceProvider.PublishAndWaitAsync(new ClientRegisteredIntegrationEvent(withRoom.UserId, withRoom.Email, "Room", "Left"));

            (await CountClientsAsync()).Should().Be(before + 1);
        });
    }

    /// <summary>A guest checkout that needs a new client is refused at the limit before an account is created, and goes through under it.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ClientLimit_GuestCheckoutIsRefusedAtTheLimitAndLeavesNoAccount()
    {
        await OrdersTestSeeds.EnableBankTransferAsync(factory);
        var productId = await OrdersTestSeeds.SeedProductAsync(factory);
        var before = await CountClientsAsync();
        var refusedEmail = $"limit-guest-{Guid.NewGuid():N}@example.test";

        await WithLimitsAsync(o => o.MaxClients = before, async () =>
        {
            var response = await factory.CreateClient().PostAsJsonAsync("/api/orders", GuestOrder(productId, refusedEmail));

            response.StatusCode.Should().Be(HttpStatusCode.Conflict);
            await OrdersTestSeeds.AssertCodeAsync(response, HostpanelErrorCodes.INSTANCE_CLIENT_LIMIT_REACHED);
            await AssertNoAccountAsync(refusedEmail);
            (await CountClientsAsync()).Should().Be(before);
        });

        await WithLimitsAsync(o => o.MaxClients = before + 1, async () =>
        {
            var accepted = await factory.CreateClient().PostAsJsonAsync("/api/orders", GuestOrder(productId, $"limit-guest-ok-{Guid.NewGuid():N}@example.test"));

            accepted.StatusCode.Should().Be(HttpStatusCode.Created, await accepted.Content.ReadAsStringAsync());
            (await CountClientsAsync()).Should().Be(before + 1);
        });
    }

    /// <summary>An order by a client who already exists never asks the client limit, whatever it is.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task ClientLimitReached_AnExistingClientStillOrders()
    {
        await OrdersTestSeeds.EnableBankTransferAsync(factory);
        var productId = await OrdersTestSeeds.SeedProductAsync(factory);
        var caller = await OrdersTestSeeds.ClientCallerAsync(factory);
        var before = await CountClientsAsync();

        await WithLimitsAsync(o => o.MaxClients = before, async () =>
        {
            var response = await caller.PostAsJsonAsync(
                "/api/orders", new { paymentMethod = "bank_transfer", items = new[] { new { productId, billingCycle = BillingCycle.Monthly.ToString() } } });

            response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        });
    }

    /// <summary>Reads the limits the running host holds.</summary>
    /// <returns>The host's limits options, shared by every scope.</returns>
    private LimitsOptions Limits() => factory.Services.GetRequiredService<IOptions<LimitsOptions>>().Value;

    /// <summary>Sets a limit for the length of a test body and puts the host's limits back after it, however the body ends.</summary>
    /// <param name="set">Sets the limit under test.</param>
    /// <param name="body">The test body.</param>
    /// <returns>A task that completes when the body has run and the limits are restored.</returns>
    private async Task WithLimitsAsync(Action<LimitsOptions> set, Func<Task> body)
    {
        var limits = Limits();
        try
        {
            set(limits);
            await body();
        }
        finally
        {
            limits.MaxClients = null;
            limits.MaxProducts = null;
        }
    }

    /// <summary>Creates a product through the admin API.</summary>
    /// <param name="admin">An authenticated admin.</param>
    /// <param name="groupId">The group to put it in, or <see langword="null"/> to create one.</param>
    /// <param name="name">The product's name.</param>
    /// <returns>The API's answer.</returns>
    private static async Task<HttpResponseMessage> CreateProductAsync(HttpClient admin, int? groupId = null, string? name = null) =>
        await admin.PostAsJsonAsync("/api/products", new
        {
            groupId = groupId ?? await ProductsTestSeeds.CreateGroupAsync(admin),
            name = name ?? $"Limited {Guid.NewGuid():N}",
            type = ProductType.SharedHosting,
            monthlyPrice = 5m,
            annualPrice = 50m,
        });

    /// <summary>Creates a client through the admin API, linking an account made for it.</summary>
    /// <param name="admin">An authenticated admin.</param>
    /// <returns>The API's answer.</returns>
    private async Task<HttpResponseMessage> CreateClientAsync(HttpClient admin)
    {
        var subject = await ClientsTestSeeds.CreateUnlinkedSubjectAsync(factory, "limit-create");
        return await admin.PostAsJsonAsync("/api/clients/admin", ClientsTestSeeds.AdminCreateBody(existingUserId: subject.UserId));
    }

    /// <summary>The body of an admin client create that also creates the account.</summary>
    /// <param name="email">The new account's address.</param>
    /// <returns>The request body.</returns>
    private static object NewAccountBody(string email) => new
    {
        createNewUser = true,
        existingUserId = (string?)null,
        email,
        password = AdminTestSeeds.TestPassword,
        firstName = "New",
        lastName = "Account",
        companyName = (string?)null,
        phone = (string?)null,
        address = new { street = string.Empty, address2 = (string?)null, city = string.Empty, state = string.Empty, postCode = string.Empty, country = string.Empty },
        preferences = new
        {
            language = (string?)null,
            currency = (string?)null,
            paymentMethod = (string?)null,
            billingContact = (string?)null,
            adminNotes = (string?)null,
        },
        status = (string?)null,
        clientGroupId = (int?)null,
    };

    /// <summary>A guest checkout body for one monthly line of a product.</summary>
    /// <param name="productId">The product to order.</param>
    /// <param name="email">The guest's address.</param>
    /// <returns>The request body.</returns>
    private static object GuestOrder(int productId, string email) => new
    {
        firstName = "Ada",
        lastName = "Lovelace",
        email,
        password = AdminTestSeeds.TestPassword,
        paymentMethod = "bank_transfer",
        items = new[] { new { productId, billingCycle = BillingCycle.Monthly.ToString() } },
    };

    /// <summary>Counts the client rows.</summary>
    /// <returns>How many clients the database holds.</returns>
    private async Task<int> CountClientsAsync()
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>().Clients.AsNoTracking().CountAsync();
    }

    /// <summary>Counts the product rows.</summary>
    /// <returns>How many products the database holds.</returns>
    private async Task<int> CountProductsAsync()
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IHostpanelDbContext>().Products.AsNoTracking().CountAsync();
    }

    /// <summary>Asserts no account carries the address.</summary>
    /// <param name="email">The address that must have no account.</param>
    /// <returns>A task that completes when the check has run.</returns>
    private async Task AssertNoAccountAsync(string email)
    {
        using var scope = factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>().FindByEmailAsync(email)).Should().BeNull();
    }
}
