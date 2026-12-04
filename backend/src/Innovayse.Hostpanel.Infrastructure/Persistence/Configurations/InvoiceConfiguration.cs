using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Clients;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for the <see cref="Invoice"/> aggregate.</summary>
public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    /// <summary>Column width for a three-character ISO 4217 currency code.</summary>
    private const int CurrencyCodeLength = 3;

    /// <summary>Column width for the source system's invoice number.</summary>
    private const int ExternalIdLength = 100;

    /// <summary>Configures the <c>Invoices</c> table mapping.</summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.HasKey(x => x.Id);

        // Guards CompleteGatewayPaymentHandler's read-then-write racing itself (result-page
        // auto-check vs. retry button vs. the reconciler) and double-recording the same bank payment.
        builder.UseXminConcurrencyToken();

        builder.Property(x => x.ClientId).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.DueDate).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        // Stamped by BillingDocumentVersionInterceptor; the accounting sync reads its ticks as the document version.
        builder.Property(x => x.UpdatedAt).IsRequired();
        builder.Property(x => x.PaidAt);
        builder.Property(x => x.LapsedAt);

        // Recomputed from the lines on every change; the default is what every invoice raised before
        // product snapshots were kept is, since none of its lines can be known to be digital.
        builder.Property(x => x.HasDigitalItems).IsRequired().HasDefaultValue(false);

        builder.Property(x => x.Total).HasColumnType("numeric(18,4)").IsRequired();
        builder.Property(x => x.GatewayTransactionId).HasMaxLength(255);
        builder.Property(x => x.GatewaySessionPaymentReference).HasMaxLength(255);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.InvoiceDate).IsRequired();
        builder.Property(x => x.PaymentMethod).HasMaxLength(100);
        builder.Property(x => x.GatewayModule).HasMaxLength(100);
        builder.Property(x => x.GatewayOrderId).HasMaxLength(255);
        builder.Property(x => x.GatewayStartedAt);
        builder.Property(x => x.GatewayCheckedAt);
        builder.Property(x => x.GatewayCheckCount).HasDefaultValue(0).IsRequired();
        builder.Property(x => x.GatewayConcludedAt);
        builder.Property(x => x.GatewayStalledNotifiedAt);
        builder.Property(x => x.GatewayUnreferencedNotifiedAt);
        builder.Property(x => x.GatewayReversalNotifiedAt);

        // Stored by name, so a reason appended later never shifts the meaning of a stored row.
        builder.Property(x => x.GatewayFailureReason).HasConversion<string>().HasMaxLength(40);

        // A credit top-up invoice: one fixed line that puts its amount on the client's balance when paid. Existing rows are not.
        builder.Property(x => x.IsCreditTopUp).IsRequired().HasDefaultValue(false);

        // Set while the client's manual bank transfer waits for staff; what tells it apart from any other PaymentPending invoice.
        builder.Property(x => x.BankTransferRequestedAt);

        // The idempotency key of a gateway refund that was claimed and not yet recorded, and the amount it was for.
        builder.Property(x => x.PendingRefundId);
        builder.Property(x => x.PendingRefundAmount).HasColumnType("numeric(18,4)");
        // The sum of the account credit notes issued and not voided; defaults to nothing for every invoice raised before credit notes.
        builder.Property(x => x.CreditNotedAmount).HasColumnType("numeric(18,4)").IsRequired().HasDefaultValue(0m);
        builder.Property(x => x.TaxRate).HasColumnType("numeric(5,2)").IsRequired();

        // Raised under the reverse charge: no tax, and the client's VAT number as it stood, printed on the document.
        // Existing invoices were not.
        builder.Property(x => x.ReverseCharge).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.ClientVatNumber).HasMaxLength(Client.TaxIdMaxLength);
        builder.Property(x => x.Tax).HasColumnType("numeric(18,4)").IsRequired();
        builder.Property(x => x.SubTotal).HasColumnType("numeric(18,4)").IsRequired();
        builder.Property(x => x.Credit).HasColumnType("numeric(18,4)").IsRequired();
        // The ISO 4217 code every amount on this invoice is in. Backfilled to USD by the
        // AddInvoiceCurrency migration, because every invoice raised before it was a dollar figure.
        builder.Property(x => x.Currency).IsRequired().HasMaxLength(CurrencyCodeLength);

        // The source system's invoice number, kept for migration de-duplication. A source number is
        // unique only within one source, so it is unique per client, and only where one is set.
        builder.Property(x => x.ExternalId).HasMaxLength(ExternalIdLength);

        // One index per read the handlers run: the client's invoice list, the overdue sweep
        // (Status, DueDate), the newest-first lists, the paid-in-period reports (Status, PaidAt),
        // and the reconciler's gateway-session lookup, which only ever reads invoices with a session.
        builder.HasIndex(x => x.ClientId);
        builder.HasIndex(x => new { x.Status, x.DueDate });
        builder.HasIndex(x => x.CreatedAt);
        builder.HasIndex(x => new { x.Status, x.PaidAt });
        builder.HasIndex(x => x.GatewayOrderId)
            .HasFilter("\"GatewayOrderId\" IS NOT NULL");
        builder.HasIndex(x => new { x.ClientId, x.ExternalId })
            .IsUnique()
            .HasFilter("\"ExternalId\" IS NOT NULL");

        // Navigation: Invoice owns a collection of InvoiceItems via private backing field _items.
        builder.HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Items)
            .HasField("_items")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // Navigation: Invoice owns a collection of InvoiceTransactions via private backing field _transactions.
        builder.HasMany(x => x.Transactions)
            .WithOne()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Transactions)
            .HasField("_transactions")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // A client who still has this record cannot be deleted: billing, service and support history
        // is kept, so the database refuses the delete instead of leaving rows without an owner.
        builder.HasOne<Client>()
            .WithMany()
            .HasForeignKey(x => x.ClientId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
