using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Plugins.Common;
using Innovayse.Hostpanel.Domain.Clients.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Adapters.Plugins;

/// <summary>
/// The host API's <see cref="IPluginHostBillingDocumentsApi"/> against Postgres, reached the way a plugin call reaches it
/// (<see cref="IPluginCallServices"/>): only an admin-area call of an enabled accounting sync plugin reads, anything else
/// is refused before reading; pages are keyset by id, never hold drafts, honour <c>ChangedSince</c>, and a cursor works
/// only with the query that issued it.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class PluginBillingDocumentsApiTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>A client-area call is refused with NotAllowed, even for an enabled accounting plugin.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ClientAreaCall_IsNotAllowed()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        using var scope = scenario.Services.CreateScope();
        var api = Api(scope, PluginCallBinding.ForClient(scenario.First.PluginId, clientId, "client-ref", ClientPermission.All));

        var read = () => api.GetBillingDocumentsAsync(new BillingDocumentQuery(BillingDocumentKind.Invoice), CancellationToken.None);

        (await read.Should().ThrowAsync<PluginHostAccessException>()).Which.Failure.Should().Be(PluginHostAccessFailure.NotAllowed);
    }

    /// <summary>An admin-area call of a plugin that is not an enabled accounting sync plugin is refused with NotAllowed.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task PluginWithoutTheCapability_IsNotAllowed()
    {
        using var scenario = new AccountingSyncScenario(factory);
        using var scope = scenario.Services.CreateScope();
        var api = Api(scope, PluginCallBinding.WithoutClient($"other-{Guid.NewGuid():N}"));

        var read = () => api.GetBillingDocumentsAsync(new BillingDocumentQuery(BillingDocumentKind.Invoice), CancellationToken.None);

        (await read.Should().ThrowAsync<PluginHostAccessException>()).Which.Failure.Should().Be(PluginHostAccessFailure.NotAllowed);
    }

    /// <summary>A page size out of range is an argument error, for an allowed caller.</summary>
    /// <param name="pageSize">The page size asked for.</param>
    /// <returns>A task.</returns>
    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task PageSizeOutOfRange_IsRefused(int pageSize)
    {
        using var scenario = new AccountingSyncScenario(factory);
        using var scope = scenario.Services.CreateScope();
        var api = Api(scope, PluginCallBinding.WithoutClient(scenario.First.PluginId));

        var read = () => api.GetBillingDocumentsAsync(
            new BillingDocumentQuery(BillingDocumentKind.Invoice, PageSize: pageSize), CancellationToken.None);

        await read.Should().ThrowAsync<ArgumentException>();
    }

    /// <summary>
    /// Pages follow each other by id without gaps or repeats, drafts are left out, and the last page has no cursor. Every
    /// document changed since the filter moment is read; one changed before it is not.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Pages_WalkIssuedDocumentsChangedSinceTheFilter()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var before = await scenario.SeedInvoiceAsync(clientId);

        // Far past every other test's clock, so the filter reads this test's documents only.
        scenario.Clock.Advance(TimeSpan.FromDays(3650));
        var since = scenario.Clock.GetUtcNow();
        var issued = new List<int>();
        for (var i = 0; i < 5; i++)
        {
            issued.Add(await scenario.SeedInvoiceAsync(clientId));
        }

        var draft = await scenario.SeedInvoiceAsync(clientId, draft: true);

        using var scope = scenario.Services.CreateScope();
        var api = Api(scope, PluginCallBinding.WithoutClient(scenario.First.PluginId));
        var read = new List<int>();
        string? cursor = null;
        var pages = 0;
        do
        {
            var page = await api.GetBillingDocumentsAsync(
                new BillingDocumentQuery(BillingDocumentKind.Invoice, since, cursor, PageSize: 2), CancellationToken.None);
            page.Documents.Count.Should().BeLessThanOrEqualTo(2);
            read.AddRange(page.Documents.Select(d => d.DocumentId));
            cursor = page.NextCursor;
            pages++;
        }
        while (cursor is not null && pages < 100);

        read.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        read.Should().Contain(issued);
        read.Should().NotContain(draft);
        read.Should().NotContain(before);
    }

    /// <summary>A cursor presented with another query, or a cursor that is not one at all, is an argument error.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task ForeignCursor_IsRefused()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        await scenario.SeedInvoiceAsync(clientId);
        await scenario.SeedInvoiceAsync(clientId);
        using var scope = scenario.Services.CreateScope();
        var api = Api(scope, PluginCallBinding.WithoutClient(scenario.First.PluginId));
        var first = await api.GetBillingDocumentsAsync(
            new BillingDocumentQuery(BillingDocumentKind.Invoice, PageSize: 1), CancellationToken.None);
        first.NextCursor.Should().NotBeNull();

        var otherKind = () => api.GetBillingDocumentsAsync(
            new BillingDocumentQuery(BillingDocumentKind.CreditNote, Cursor: first.NextCursor, PageSize: 1), CancellationToken.None);
        var otherFilter = () => api.GetBillingDocumentsAsync(
            new BillingDocumentQuery(BillingDocumentKind.Invoice, TestMoments.Seeded, first.NextCursor, PageSize: 1), CancellationToken.None);
        var garbage = () => api.GetBillingDocumentsAsync(
            new BillingDocumentQuery(BillingDocumentKind.Invoice, Cursor: "not a cursor!", PageSize: 1), CancellationToken.None);

        await otherKind.Should().ThrowAsync<ArgumentException>();
        await otherFilter.Should().ThrowAsync<ArgumentException>();
        await garbage.Should().ThrowAsync<ArgumentException>();
    }

    /// <summary>Builds the host API a plugin call with the given binding receives.</summary>
    /// <param name="scope">The scope of the scenario host.</param>
    /// <param name="binding">The call.</param>
    /// <returns>The billing documents API of that call.</returns>
    private static IPluginHostBillingDocumentsApi Api(IServiceScope scope, PluginCallBinding binding)
    {
        var host = scope.ServiceProvider.GetRequiredService<IPluginCallServices>().Create(binding).Host;
        return host.Should().BeAssignableTo<IPluginHostBillingDocumentsApi>().Subject;
    }
}
