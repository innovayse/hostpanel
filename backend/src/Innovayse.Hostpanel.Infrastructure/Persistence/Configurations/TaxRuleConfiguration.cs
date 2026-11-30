using Innovayse.Hostpanel.Domain.Billing;
using Innovayse.Hostpanel.Domain.Billing.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core table and column configuration for <see cref="TaxRule"/>.</summary>
public sealed class TaxRuleConfiguration : IEntityTypeConfiguration<TaxRule>
{
    /// <summary>Widest the stored name of a <see cref="TaxType"/> or a <see cref="TaxRuleAudience"/> can be.</summary>
    private const int EnumNameLength = 20;

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<TaxRule> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(TaxRule.NameMaxLength);
        // No country is the default rule.
        builder.Property(x => x.Country).HasMaxLength(TaxRule.CountryLength);
        builder.Property(x => x.Region).HasMaxLength(TaxRule.RegionMaxLength);
        builder.Property(x => x.RatePercent).IsRequired().HasColumnType("numeric(6,3)");
        builder.Property(x => x.IsEnabled).IsRequired();
        builder.Property(x => x.Type).IsRequired().HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(x => x.AppliesTo).IsRequired().HasConversion<string>().HasMaxLength(EnumNameLength);

        // One rule per place and audience for every writer. Nulls count as equal, so a second country-wide rule is refused too.
        builder.HasIndex(x => new { x.Country, x.Region, x.AppliesTo }).IsUnique().AreNullsDistinct(false);

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_TaxRules_RatePercent",
            "\"RatePercent\" >= 0 AND \"RatePercent\" <= 100"));
    }
}
