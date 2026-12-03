using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Innovayse.Hostpanel.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innovayse.Hostpanel.Integration.Tests.Billing;

/// <summary>
/// <see cref="AccountingEventRecordInterceptor"/> and <see cref="BillingDocumentVersionInterceptor"/> against Postgres: each
/// billing document change writes its record for every enabled accounting plugin in the change's own save, in the order
/// the changes happened, with ids bound even for rows inserted in the same save; keys are built from ids and stay stable;
/// nothing is written without a plugin, for a draft, or when domain events are suppressed; and the version grows.
/// </summary>
/// <param name="factory">The shared API + PostgreSQL host.</param>
public sealed class AccountingEventRecordInterceptorTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>An invoice inserted issued writes one issued record per enabled plugin, bound to the new invoice's id.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task InsertingAnIssuedInvoice_WritesIssuedForEveryPlugin()
    {
        using var scenario = new AccountingSyncScenario(factory, plugins: 2);
        var clientId = await scenario.SeedClientAsync();

        var invoiceId = await scenario.SeedInvoiceAsync(clientId);

        var records = await scenario.InvoiceRecordsAsync(invoiceId);
        records.Select(r => (r.PluginId, r.Kind)).Should().BeEquivalentTo(
            scenario.Plugins.Select(p => (p.PluginId, AccountingEventKind.InvoiceIssued)));
        records.Should().OnlyContain(r => r.InvoiceId == invoiceId && r.Status == AccountingEventStatus.Pending);
        records.Select(r => r.IdempotencyKey).Should().OnlyContain(k => k == $"billing:invoice:{invoiceId}:issued");
    }

    /// <summary>A draft writes nothing; publishing it writes the issued record.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Draft_WritesNothingUntilPublished()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId, draft: true);

        (await scenario.InvoiceRecordsAsync(invoiceId)).Should().BeEmpty();

        await scenario.MutateAsync(invoiceId, i => i.Publish());

        (await scenario.InvoiceRecordsAsync(invoiceId)).Select(r => r.Kind).Should().Equal(AccountingEventKind.InvoiceIssued);
    }

    /// <summary>
    /// A payment that settles the invoice writes the payment record before the paid record; a part refund writes a refund
    /// record naming its own transaction; cancelling writes voided. Each key is built from ids only.
    /// </summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task PaymentRefundAndCancel_WriteTheirKindsInOrder()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var paidId = await scenario.SeedInvoiceAsync(clientId);
        var now = TestMoments.Seeded;

        await scenario.MutateAsync(paidId, i => i.Settle("manual", "pay-1", now, TransactionSource.Manual));
        await scenario.MutateAsync(paidId, i => i.AddRefund(now, "manual", "ref-1", 4m, 0m, null, false, TransactionSource.Manual));

        var records = await scenario.InvoiceRecordsAsync(paidId);
        records.Select(r => r.Kind).Should().Equal(
            AccountingEventKind.InvoiceIssued,
            AccountingEventKind.PaymentRecorded,
            AccountingEventKind.InvoicePaid,
            AccountingEventKind.Refunded);
        var payment = records[1];
        var refund = records[3];
        payment.InvoiceTransactionId.Should().NotBeNull().And.BePositive();
        refund.InvoiceTransactionId.Should().NotBeNull().And.NotBe(payment.InvoiceTransactionId);
        payment.IdempotencyKey.Should().Be($"billing:invoice:{paidId}:payment:{payment.InvoiceTransactionId}");
        refund.IdempotencyKey.Should().Be($"billing:invoice:{paidId}:refund:{refund.InvoiceTransactionId}");

        var cancelledId = await scenario.SeedInvoiceAsync(clientId);
        await scenario.MutateAsync(cancelledId, i => i.Cancel(now));

        (await scenario.InvoiceRecordsAsync(cancelledId)).Select(r => r.Kind).Should().Equal(
            AccountingEventKind.InvoiceIssued, AccountingEventKind.InvoiceVoided);
    }

    /// <summary>Changing an issued invoice's line writes an updated record, with a version later than the issue's.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task EditingAnIssuedInvoice_WritesUpdatedWithAGrowingVersion()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId);

        await scenario.MutateAsync(invoiceId, i => i.UpdateItem(i.Items[0].Id, "Licence, renewed", 12m, 2));
        await scenario.MutateAsync(invoiceId, i => i.UpdateItem(i.Items[0].Id, "Licence, renewed", 13m, 2));

        var records = await scenario.InvoiceRecordsAsync(invoiceId);
        records.Select(r => r.Kind).Should().Equal(
            AccountingEventKind.InvoiceIssued, AccountingEventKind.InvoiceUpdated, AccountingEventKind.InvoiceUpdated);
        records[1].DocumentVersion.Should().BeGreaterThan(records[0].DocumentVersion);
        records[2].DocumentVersion.Should().BeGreaterThan(records[1].DocumentVersion, "two saves in the same instant still grow the version");
        records[1].IdempotencyKey.Should().NotBe(records[2].IdempotencyKey);
    }

    /// <summary>A credit note inserted issued writes its issued record, bound to the new note's id; voiding it writes voided.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CreditNote_WritesIssuedThenVoided()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId);
        await scenario.MutateAsync(invoiceId, i => i.Settle("manual", "pay-cn", TestMoments.Seeded, TransactionSource.Manual));

        var noteId = await scenario.IssueCreditNoteAsync(invoiceId);
        await scenario.VoidCreditNoteAsync(noteId);

        var records = await scenario.CreditNoteRecordsAsync(noteId);
        records.Select(r => r.Kind).Should().Equal(AccountingEventKind.CreditNoteIssued, AccountingEventKind.CreditNoteVoided);
        records.Select(r => r.IdempotencyKey).Should().Equal(
            $"billing:creditnote:{noteId}:issued", $"billing:creditnote:{noteId}:voided");
        records.Should().OnlyContain(r => r.InvoiceId == null);
    }

    /// <summary>With no accounting plugin enabled nothing is written, though the version is still stamped.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task NoEnabledPlugin_WritesNoRecordButStampsTheVersion()
    {
        using var scenario = new AccountingSyncScenario(factory, plugins: 0);
        var clientId = await scenario.SeedClientAsync();

        var invoiceId = await scenario.SeedInvoiceAsync(clientId);

        (await scenario.InvoiceRecordsAsync(invoiceId)).Should().BeEmpty();
        using var scope = scenario.Services.CreateScope();
        var invoice = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Invoices
            .AsNoTracking().SingleAsync(i => i.Id == invoiceId);
        invoice.UpdatedAt.Should().NotBe(default);
    }

    /// <summary>A save in a scope that discards domain events writes no record.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task SuppressedDomainEvents_WriteNoRecord()
    {
        using var scenario = new AccountingSyncScenario(factory);
        var clientId = await scenario.SeedClientAsync();
        var invoiceId = await scenario.SeedInvoiceAsync(clientId, draft: true);

        using (var scope = scenario.Services.CreateScope())
        {
            using var suppression = scope.ServiceProvider.GetRequiredService<IDomainEventGate>().Suppress();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var invoice = await db.Invoices.Include(i => i.Items).Include(i => i.Transactions).SingleAsync(i => i.Id == invoiceId);
            invoice.Publish();
            await db.SaveChangesAsync(CancellationToken.None);
        }

        (await scenario.InvoiceRecordsAsync(invoiceId)).Should().BeEmpty();
    }
}
