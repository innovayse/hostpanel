using Innovayse.Hostpanel.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core table and column configuration for <see cref="ServiceOption"/>.</summary>
public sealed class ServiceOptionConfiguration : IEntityTypeConfiguration<ServiceOption>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<ServiceOption> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ClientServiceId).IsRequired();

        // Snapshotted ids with no foreign key: the catalogue row may be removed while services still run with it.
        builder.Property(x => x.ProductOptionGroupId).IsRequired();
        builder.Property(x => x.ProductOptionId);
        builder.Property(x => x.GroupName).IsRequired().HasMaxLength(ServiceOption.NameMaxLength);
        builder.Property(x => x.OptionName).HasMaxLength(ServiceOption.NameMaxLength);
        builder.Property(x => x.Quantity).IsRequired();
        builder.Property(x => x.TextValue).HasMaxLength(ServiceOption.TextMaxLength);
        builder.Property(x => x.RecurringAmount).HasColumnType("numeric(18,4)").IsRequired();

        // The database backs up what the entity already refuses: no unit count below one, no negative amount.
        builder.ToTable("ServiceOptions", table =>
        {
            table.HasCheckConstraint("CK_ServiceOptions_QuantityPositive", "\"Quantity\" >= 1");
            table.HasCheckConstraint("CK_ServiceOptions_RecurringAmountNotNegative", "\"RecurringAmount\" >= 0");
        });

        // A service answers each group once.
        builder.HasIndex(x => new { x.ClientServiceId, x.ProductOptionGroupId }).IsUnique();
    }
}
