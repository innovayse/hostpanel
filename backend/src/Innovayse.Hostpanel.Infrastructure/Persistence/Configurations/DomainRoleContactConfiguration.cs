using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for the <see cref="DomainRoleContact"/> entity.</summary>
internal sealed class DomainRoleContactConfiguration : IEntityTypeConfiguration<DomainRoleContact>
{
    /// <summary>
    /// The name of the unique index on the domain and the role, named here so <see cref="AppDbContext"/> can tell its violation
    /// from any other.
    /// </summary>
    public const string DomainRoleIndex = "IX_DomainRoleContacts_DomainId_Role";

    /// <summary>Configures the <c>DomainRoleContacts</c> table mapping.</summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<DomainRoleContact> builder)
    {
        builder.HasKey(x => x.Id);

        // Two saves of the contacts of one domain cannot mix their fields in one row; the later one fails with
        // ConcurrencyConflictException. The domain row has a token of its own, but a contact change does not write it.
        builder.UseXminConcurrencyToken();

        builder.Property(x => x.DomainId).IsRequired();
        builder.Property(x => x.Role).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.FirstName).IsRequired().HasMaxLength(ContactPerson.NameMaxLength);
        builder.Property(x => x.LastName).IsRequired().HasMaxLength(ContactPerson.NameMaxLength);
        builder.Property(x => x.Phone).IsRequired().HasMaxLength(ContactPerson.PhoneMaxLength);
        builder.Property(x => x.Email).IsRequired().HasMaxLength(ContactPerson.EmailMaxLength);

        // One person per role; the index also serves the per-domain load.
        builder.HasIndex(x => new { x.DomainId, x.Role }).IsUnique().HasDatabaseName(DomainRoleIndex);
    }
}
