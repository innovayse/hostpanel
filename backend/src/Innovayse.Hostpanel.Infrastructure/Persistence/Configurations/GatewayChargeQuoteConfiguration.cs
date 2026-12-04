using Innovayse.Hostpanel.Domain.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for the <see cref="GatewayChargeQuote"/> aggregate.</summary>
public sealed class GatewayChargeQuoteConfiguration : IEntityTypeConfiguration<GatewayChargeQuote>
{
    /// <summary>Configures the <c>GatewayChargeQuotes</c> table mapping.</summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<GatewayChargeQuote> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.InvoiceId).IsRequired();
        builder.Property(x => x.GatewayModuleId).IsRequired().HasMaxLength(GatewayChargeQuote.MaxLength);
        builder.Property(x => x.GatewayOrderId).IsRequired().HasMaxLength(GatewayChargeQuote.MaxLength);
        builder.Property(x => x.InvoiceCurrency).IsRequired().HasMaxLength(CurrencyCode.Length);
        builder.Property(x => x.InvoiceAmountMinor).IsRequired();
        builder.Property(x => x.ChargeCurrency).IsRequired().HasMaxLength(CurrencyCode.Length);
        builder.Property(x => x.ChargeCurrencyNumeric).IsRequired().HasMaxLength(GatewayChargeQuote.NumericLength);
        builder.Property(x => x.ChargeAmountMinor).IsRequired();

        // Wide enough for any pair of panel currencies, a rate far below or far above one.
        builder.Property(x => x.Rate).IsRequired().HasPrecision(28, 12);
        builder.Property(x => x.QuotedAt).IsRequired();

        // Settlement finds the quote of the session it settles; one session has one quote.
        builder.HasIndex(x => new { x.GatewayModuleId, x.GatewayOrderId }).IsUnique();
        builder.HasIndex(x => x.InvoiceId);

        // The quote is the evidence of what the payer was charged, so its invoice is kept.
        builder.HasOne<Invoice>()
            .WithMany()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
