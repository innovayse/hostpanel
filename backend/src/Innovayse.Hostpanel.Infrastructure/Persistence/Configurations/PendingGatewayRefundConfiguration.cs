using Innovayse.Hostpanel.Domain.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for the <see cref="PendingGatewayRefund"/> aggregate.</summary>
public sealed class PendingGatewayRefundConfiguration : IEntityTypeConfiguration<PendingGatewayRefund>
{
    /// <summary>Column width for a <c>PendingGatewayRefundStatus</c> name stored as text.</summary>
    private const int StatusLength = 20;

    /// <summary>Configures the <c>PendingGatewayRefunds</c> table mapping.</summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<PendingGatewayRefund> builder)
    {
        builder.HasKey(x => x.Id);

        // The refund handler, the scheduled pass and a plugin's read request can settle the same row; the second save loses.
        builder.UseXminConcurrencyToken();

        builder.Property(x => x.InvoiceId).IsRequired();
        builder.Property(x => x.GatewayModuleId).IsRequired().HasMaxLength(PendingGatewayRefund.MaxLength);
        builder.Property(x => x.GatewayOrderId).IsRequired().HasMaxLength(PendingGatewayRefund.MaxLength);
        builder.Property(x => x.RefundId).IsRequired().HasMaxLength(PendingGatewayRefund.MaxRefundIdLength);
        builder.Property(x => x.Amount).HasColumnType("numeric(18,4)").IsRequired();
        builder.Property(x => x.AmountMinor).IsRequired();
        builder.Property(x => x.AlreadyRefundedMinor).IsRequired();
        builder.Property(x => x.PaymentTransactionId).HasMaxLength(PendingGatewayRefund.MaxLength);
        builder.Property(x => x.GatewayReference).IsRequired().HasMaxLength(PendingGatewayRefund.MaxReferenceLength);
        builder.Property(x => x.ClaimUrl).HasMaxLength(PendingGatewayRefund.MaxClaimUrlLength);
        builder.Property(x => x.Notes).HasMaxLength(PendingGatewayRefund.MaxNotesLength);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(StatusLength);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.CheckedAt);
        builder.Property(x => x.ResolvedAt);
        builder.Property(x => x.AttentionReason).HasMaxLength(PendingGatewayRefund.MaxAttentionReasonLength);
        builder.Property(x => x.OverdueAlertedAt);
        builder.Property(x => x.CreditNoteNumber).HasMaxLength(CreditNote.MaxNumberLength);

        builder.Ignore(x => x.IsPending);
        builder.Ignore(x => x.HoldsReservation);

        // One refund id, one pending record: a retry that answers pending again finds the row instead of adding one.
        builder.HasIndex(x => x.RefundId).IsUnique();

        // The scheduled pass reads pending refunds by age; the refund path and a read request read them per invoice and order.
        builder.HasIndex(x => new { x.Status, x.CheckedAt });
        builder.HasIndex(x => new { x.InvoiceId, x.Status });
        builder.HasIndex(x => new { x.GatewayModuleId, x.GatewayOrderId });

        // The record is part of the invoice's refund history, so an invoice that has one is kept.
        builder.HasOne<Invoice>()
            .WithMany()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
