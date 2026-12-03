using Innovayse.Hostpanel.Domain.Orders;
using Innovayse.Hostpanel.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core table and column configuration for <see cref="OrderItemOption"/>.</summary>
public sealed class OrderItemOptionConfiguration : IEntityTypeConfiguration<OrderItemOption>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<OrderItemOption> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OrderItemId).IsRequired();

        // Snapshotted ids with no foreign key: the catalogue row may be removed after the order was placed.
        builder.Property(x => x.ProductOptionGroupId).IsRequired();
        builder.Property(x => x.ProductOptionId);
        builder.Property(x => x.GroupName).IsRequired().HasMaxLength(ProductOptionGroup.NameMaxLength);
        builder.Property(x => x.OptionName).HasMaxLength(ProductOption.NameMaxLength);
        builder.Property(x => x.Quantity).IsRequired();
        builder.Property(x => x.TextValue).HasMaxLength(ChosenProductOption.TextMaxLength);
        builder.Property(x => x.RecurringAmount).HasColumnType("numeric(18,4)").IsRequired();
        builder.Property(x => x.SetupAmount).HasColumnType("numeric(18,4)").IsRequired();

        // The database backs up what the entity already refuses: no unit count below one, no negative amount.
        builder.ToTable("OrderItemOptions", table =>
        {
            table.HasCheckConstraint("CK_OrderItemOptions_QuantityPositive", "\"Quantity\" >= 1");
            table.HasCheckConstraint(
                "CK_OrderItemOptions_AmountsNotNegative", "\"RecurringAmount\" >= 0 AND \"SetupAmount\" >= 0");
        });

        // A line answers each group once.
        builder.HasIndex(x => new { x.OrderItemId, x.ProductOptionGroupId }).IsUnique();
    }
}
