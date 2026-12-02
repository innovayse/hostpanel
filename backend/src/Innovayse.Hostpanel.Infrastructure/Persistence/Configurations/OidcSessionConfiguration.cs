using Innovayse.Hostpanel.Infrastructure.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core table configuration for <see cref="OidcSession"/>.</summary>
public sealed class OidcSessionConfiguration : IEntityTypeConfiguration<OidcSession>
{
    /// <summary>Configures the <c>OidcSessions</c> table mapping.</summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<OidcSession> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasMaxLength(OidcSession.MaxKeyLength);
        builder.Property(x => x.Subject).IsRequired().HasMaxLength(OidcSession.MaxKeyLength);
        builder.Property(x => x.ProviderSessionId).HasMaxLength(OidcSession.MaxKeyLength);
        builder.Property(x => x.Ticket).IsRequired();

        // Revoke-all deletes by subject; a back-channel logout that names a provider session deletes by that id;
        // the lazy cleanup scans by expiry.
        builder.HasIndex(x => x.Subject);
        builder.HasIndex(x => x.ProviderSessionId);
        builder.HasIndex(x => x.ExpiresAt);
    }
}
