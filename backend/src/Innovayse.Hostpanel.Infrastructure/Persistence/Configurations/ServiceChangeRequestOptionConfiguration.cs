using Innovayse.Hostpanel.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core table and column configuration for <see cref="ServiceChangeRequestOption"/>.</summary>
public sealed class ServiceChangeRequestOptionConfiguration : IEntityTypeConfiguration<ServiceChangeRequestOption>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<ServiceChangeRequestOption> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ServiceChangeRequestId).IsRequired();
        builder.Property(x => x.IsCarried).IsRequired();

        // Snapshotted ids with no foreign key, as on ServiceOption: the catalogue row may be removed later.
        builder.Property(x => x.ProductOptionGroupId).IsRequired();
        builder.Property(x => x.ProductOptionId);
        builder.Property(x => x.GroupName).IsRequired().HasMaxLength(ServiceOption.NameMaxLength);
        builder.Property(x => x.OptionName).HasMaxLength(ServiceOption.NameMaxLength);
        builder.Property(x => x.Quantity).IsRequired();
        builder.Property(x => x.TextValue).HasMaxLength(ServiceOption.TextMaxLength);
        builder.Property(x => x.RecurringAmount).HasColumnType("numeric(18,4)").IsRequired();

        builder.ToTable("ServiceChangeRequestOptions", table =>
        {
            table.HasCheckConstraint("CK_ServiceChangeRequestOptions_QuantityPositive", "\"Quantity\" >= 1");
            table.HasCheckConstraint("CK_ServiceChangeRequestOptions_RecurringAmountNotNegative", "\"RecurringAmount\" >= 0");
        });

        builder.HasIndex(x => x.ServiceChangeRequestId);
    }
}
