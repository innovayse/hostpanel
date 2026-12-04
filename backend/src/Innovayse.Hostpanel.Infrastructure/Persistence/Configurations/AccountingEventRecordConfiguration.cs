using Innovayse.Hostpanel.Domain.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for the <see cref="AccountingEventRecord"/> aggregate.</summary>
public sealed class AccountingEventRecordConfiguration : IEntityTypeConfiguration<AccountingEventRecord>
{
    /// <summary>Column width for the plugin id an accounting plugin declares for itself.</summary>
    private const int PluginIdLength = 100;

    /// <summary>Column width for an <c>AccountingEventKind</c> or <c>AccountingEventStatus</c> name stored as text.</summary>
    private const int EnumNameLength = 20;

    /// <summary>Configures the <c>AccountingEventRecords</c> table mapping.</summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<AccountingEventRecord> builder)
    {
        builder.HasKey(x => x.Id);

        // Two dispatchers that read the same due record cannot both claim it: the second save fails with a
        // concurrency conflict, so one plugin call is made per claim.
        builder.UseXminConcurrencyToken();

        builder.Property(x => x.PluginId).IsRequired().HasMaxLength(PluginIdLength);
        builder.Property(x => x.Kind).IsRequired().HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(x => x.InvoiceId);
        builder.Property(x => x.CreditNoteId);
        builder.Property(x => x.InvoiceTransactionId);
        builder.Property(x => x.DeletedInvoiceId);
        builder.Property(x => x.DeletedCreditNoteId);
        builder.Property(x => x.DeletedInvoiceTransactionId);
        builder.Property(x => x.DocumentSnapshot).HasColumnType("jsonb");
        builder.Property(x => x.DocumentVersion).IsRequired();
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(x => x.Attempts).IsRequired();
        builder.Property(x => x.NextAttemptAt).IsRequired();
        builder.Property(x => x.LastErrorCode).HasMaxLength(AccountingEventRecord.ErrorCodeMaxLength);
        builder.Property(x => x.CompletedAt);
        builder.Property(x => x.CreatedAt).IsRequired();

        // Computed from the ids; never stored, so it can never disagree with them.
        builder.Ignore(x => x.IdempotencyKey);
        builder.Ignore(x => x.IsCreditNoteEvent);
        builder.Ignore(x => x.IsDocumentDeleted);
        builder.Ignore(x => x.SubjectInvoiceId);
        builder.Ignore(x => x.SubjectCreditNoteId);
        builder.Ignore(x => x.SubjectTransactionId);

        // A record is about exactly one document, existing or deleted. A delete that would null a record's document
        // without the record having been kept (KeepForDeletedDocument) fails here instead of losing the event.
        builder.ToTable(t => t.HasCheckConstraint(
            "CK_AccountingEventRecords_OneDocument",
            "(COALESCE(\"InvoiceId\", \"DeletedInvoiceId\") IS NULL) <> (COALESCE(\"CreditNoteId\", \"DeletedCreditNoteId\") IS NULL)"));

        // One plugin hears about one transaction once, and about one credit note change once.
        builder.HasIndex(x => new { x.PluginId, x.InvoiceTransactionId })
            .IsUnique()
            .HasFilter("\"InvoiceTransactionId\" IS NOT NULL");
        builder.HasIndex(x => new { x.PluginId, x.CreditNoteId, x.Kind })
            .IsUnique()
            .HasFilter("\"CreditNoteId\" IS NOT NULL");

        // The dispatcher's reads: due records, and the earlier unfinished records of the same plugin and document.
        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });
        builder.HasIndex(x => new { x.PluginId, x.InvoiceId, x.Id });
        builder.HasIndex(x => new { x.CreditNoteId });

        // Real foreign keys, so a record added in the same save as a new invoice, transaction or credit note is bound to
        // its key when the insert assigns it. Deleting a document (only a Draft or Cancelled invoice can be) never deletes
        // its records: the save first keeps them (their ids and, until delivered, a snapshot of the document), then the
        // delete sets these keys null, so a voided invoice is still delivered after it is gone.
        builder.HasOne<Invoice>()
            .WithMany()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<CreditNote>()
            .WithMany()
            .HasForeignKey(x => x.CreditNoteId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<InvoiceTransaction>()
            .WithMany()
            .HasForeignKey(x => x.InvoiceTransactionId)
            .OnDelete(DeleteBehavior.SetNull)
            .HasConstraintName("FK_AccountingEventRecords_InvoiceTransactionId");
    }
}
