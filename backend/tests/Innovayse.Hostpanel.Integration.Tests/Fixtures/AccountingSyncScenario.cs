using Innovayse.Hostpanel.Application.Billing.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Products.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// One accounting sync test: its own plugin ids, each a <see cref="StubAccountingSyncPlugin"/> enabled through a fake
/// resolver, a clock the test moves by hand, and the host they run on. Only these plugins are resolved, so the records
/// other tests left in the shared database name plugins this host never delivers to.
/// </summary>
internal sealed class AccountingSyncScenario : IDisposable
{
    /// <summary>The host running on <see cref="Clock"/> with the stub plugins enabled.</summary>
    private readonly WebApplicationFactory<Program> _host;

    /// <summary>Initializes a new instance of the <see cref="AccountingSyncScenario"/> class.</summary>
    /// <param name="factory">The shared host the scenario host is derived from.</param>
    /// <param name="plugins">How many stub plugins to enable; none enables no accounting plugin.</param>
    public AccountingSyncScenario(IntegrationTestFactory factory, int plugins = 1)
    {
        Clock = new ManualTimeProvider(TestMoments.Seeded);
        var resolver = new FakeAccountingSyncPluginResolver();
        Plugins = Enumerable.Range(0, plugins)
            .Select(_ => new EnabledAccountingPlugin($"ledger-{Guid.NewGuid():N}", new StubAccountingSyncPlugin()))
            .OrderBy(p => p.PluginId, StringComparer.Ordinal)
            .ToList();
        foreach (var plugin in Plugins)
        {
            resolver.Register(plugin.PluginId, plugin.Plugin);
        }

        _host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAccountingSyncPluginResolver>();
            services.AddSingleton<IAccountingSyncPluginResolver>(resolver);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        }));
    }

    /// <summary>Gets the enabled stub plugins, in plugin id order.</summary>
    public IReadOnlyList<EnabledAccountingPlugin> Plugins { get; }

    /// <summary>Gets the first enabled stub plugin.</summary>
    public EnabledAccountingPlugin First => Plugins[0];

    /// <summary>Gets the clock the host reads.</summary>
    public ManualTimeProvider Clock { get; }

    /// <summary>Gets the services of the scenario host.</summary>
    public IServiceProvider Services => _host.Services;

    /// <summary>Saves a client with a company, a tax id and an address.</summary>
    /// <returns>The client id.</returns>
    public async Task<int> SeedClientAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var client = Client.Create(
            $"subject-{Guid.NewGuid():N}", "Ada", "Lovelace", $"{Guid.NewGuid():N}@example.test", TestMoments.Seeded, "Analytical Ltd");
        db.Clients.Add(client);
        await db.SaveChangesAsync(CancellationToken.None);
        return client.Id;
    }

    /// <summary>Saves an invoice of a client with one line of 2 × 10, issued unless <paramref name="draft"/>.</summary>
    /// <param name="clientId">The client billed.</param>
    /// <param name="draft">Whether the invoice stays a draft.</param>
    /// <returns>The invoice id.</returns>
    public async Task<int> SeedInvoiceAsync(int clientId, bool draft = false)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = Clock.GetUtcNow();
        var invoice = draft
            ? Invoice.CreateDraft(clientId, now.AddDays(14), "EUR", now)
            : Invoice.Create(clientId, now.AddDays(14), "EUR", now);
        invoice.AddItem("Licence", 10m, 2, null, new ProductSnapshot(42, BillingCycle.Annual, false, "licence", null));
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync(CancellationToken.None);
        return invoice.Id;
    }

    /// <summary>Loads an invoice with its lines and transactions in a scope of its own, applies a change and saves it.</summary>
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="change">The domain change to apply.</param>
    /// <returns>A task that completes when the change is saved.</returns>
    public async Task MutateAsync(int invoiceId, Action<Invoice> change)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await db.Invoices.Include(i => i.Items).Include(i => i.Transactions).SingleAsync(i => i.Id == invoiceId);
        change(invoice);
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Issues an account credit note of 5 on a paid invoice, inserted already issued.</summary>
    /// <param name="invoiceId">The paid invoice.</param>
    /// <returns>The note id.</returns>
    public async Task<int> IssueCreditNoteAsync(int invoiceId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = await db.Invoices.Include(i => i.Transactions).SingleAsync(i => i.Id == invoiceId);
        var now = Clock.GetUtcNow();
        var note = CreditNote.Create(
            invoice, [CreditNoteItem.Create("Goodwill", 5m, 1, invoice.Currency)], CreditNoteMethod.AccountCredit, "Goodwill", now, 0m);
        note.Issue($"CN-T{Guid.NewGuid():N}"[..20], now);
        db.CreditNotes.Add(note);
        await db.SaveChangesAsync(CancellationToken.None);
        return note.Id;
    }

    /// <summary>Voids a credit note.</summary>
    /// <param name="noteId">The note.</param>
    /// <returns>A task that completes when the void is saved.</returns>
    public async Task VoidCreditNoteAsync(int noteId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var note = await db.CreditNotes.Include(n => n.Items).SingleAsync(n => n.Id == noteId);
        note.Void("Issued in error", Clock.GetUtcNow());
        await db.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Reads the records of an invoice as the database holds them, in recorded order.</summary>
    /// <param name="invoiceId">The invoice.</param>
    /// <returns>The records, untracked.</returns>
    public async Task<List<AccountingEventRecord>> InvoiceRecordsAsync(int invoiceId)
    {
        using var scope = Services.CreateScope();
        var records = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AccountingEventRecords
            .AsNoTracking()
            .Where(r => r.InvoiceId == invoiceId)
            .OrderBy(r => r.Id)
            .ToListAsync(CancellationToken.None);
        return InRecordedOrder(records);
    }

    /// <summary>
    /// Puts the records in the order the changes happened in. The database inserts a record bound to a transaction after the
    /// records of the same save that are not, so inside one save (one plugin, the same non-zero document version) the records
    /// take the ids they hold in the order of <see cref="AccountingEventRecord.DeliveryRank"/>, as the dispatcher delivers them.
    /// </summary>
    /// <param name="records">The records in id order.</param>
    /// <returns>The records in the order of the changes.</returns>
    private static List<AccountingEventRecord> InRecordedOrder(List<AccountingEventRecord> records)
    {
        var position = records.ToDictionary(r => r.Id, r => r.Id);
        foreach (var save in records.Where(r => r.DocumentVersion != 0).GroupBy(r => (r.PluginId, r.DocumentVersion)))
        {
            var slots = save.Select(r => r.Id).Order().ToList();
            var inOrder = save.OrderBy(r => r.DeliveryRank).ThenBy(r => r.Id).ToList();
            for (var i = 0; i < inOrder.Count; i++)
            {
                position[inOrder[i].Id] = slots[i];
            }
        }

        return records.OrderBy(r => position[r.Id]).ToList();
    }

    /// <summary>Reads the records of a credit note as the database holds them, in recorded order.</summary>
    /// <param name="noteId">The credit note.</param>
    /// <returns>The records, untracked.</returns>
    public async Task<List<AccountingEventRecord>> CreditNoteRecordsAsync(int noteId)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AccountingEventRecords
            .AsNoTracking()
            .Where(r => r.CreditNoteId == noteId)
            .OrderBy(r => r.Id)
            .ToListAsync(CancellationToken.None);
    }

    /// <summary>Runs one pass of the dispatch in a scope of its own.</summary>
    /// <returns>A task that completes when the pass ended.</returns>
    public async Task RunPassAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AccountingEventDispatcher>().RunAsync(CancellationToken.None);
    }

    /// <inheritdoc/>
    public void Dispose() => _host.Dispose();
}

/// <summary>An accounting stub plugin enabled on an <see cref="AccountingSyncScenario"/>, with the id it is enabled under.</summary>
/// <param name="PluginId">The plugin id its records name.</param>
/// <param name="Plugin">The stub.</param>
internal sealed record EnabledAccountingPlugin(string PluginId, StubAccountingSyncPlugin Plugin);
