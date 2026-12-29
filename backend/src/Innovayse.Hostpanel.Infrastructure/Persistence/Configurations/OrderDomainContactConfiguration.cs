using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for the <see cref="OrderDomainContact"/> entity.</summary>
internal sealed class OrderDomainContactConfiguration : IEntityTypeConfiguration<OrderDomainContact>
{
    /// <summary>Configures the <c>OrderDomainContacts</c> table mapping.</summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<OrderDomainContact> builder)
    {
        builder.ToTable("OrderDomainContacts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OrderId).IsRequired();
        builder.Property(x => x.Role).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.FirstName).IsRequired().HasMaxLength(ContactPerson.NameMaxLength);
        builder.Property(x => x.LastName).IsRequired().HasMaxLength(ContactPerson.NameMaxLength);
        builder.Property(x => x.Phone).IsRequired().HasMaxLength(ContactPerson.PhoneMaxLength);
        builder.Property(x => x.Email).IsRequired().HasMaxLength(ContactPerson.EmailMaxLength);
        builder.Property(x => x.StatedAt).IsRequired();

        // One person per role; the index also serves the per-order load.
        builder.HasIndex(x => new { x.OrderId, x.Role }).IsUnique();
    }
}
