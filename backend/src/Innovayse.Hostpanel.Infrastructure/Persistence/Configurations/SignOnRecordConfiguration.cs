using Innovayse.Hostpanel.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core table configuration for <see cref="SignOnRecord"/>.</summary>
public sealed class SignOnRecordConfiguration : IEntityTypeConfiguration<SignOnRecord>
{
    /// <summary>Configures the <c>SignOnRecords</c> table mapping.</summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<SignOnRecord> builder)
    {
        builder.HasKey(x => x.Subject);
        builder.Property(x => x.Subject).HasMaxLength(SignOnRecord.MaxSubjectLength);
        builder.Property(x => x.LastSignedInAt).IsRequired();
    }
}
