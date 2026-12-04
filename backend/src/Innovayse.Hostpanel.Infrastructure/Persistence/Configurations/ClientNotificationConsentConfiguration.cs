using Innovayse.Hostpanel.Domain.Clients;
using Innovayse.Hostpanel.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for <see cref="ClientNotificationConsent"/>: a client's consent per kind of address.</summary>
public sealed class ClientNotificationConsentConfiguration : IEntityTypeConfiguration<ClientNotificationConsent>
{
    /// <summary>Column width for an address kind name stored as text.</summary>
    private const int EnumNameLength = 20;

    /// <summary>Column width for an address fingerprint: the URL-safe Base64 of a 32-byte HMAC-SHA256, unpadded.</summary>
    private const int FingerprintLength = 43;

    /// <summary>Configures the <c>ClientNotificationConsents</c> table mapping.</summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<ClientNotificationConsent> builder)
    {
        builder.HasKey(x => x.Id);
        builder.UseXminConcurrencyToken();

        builder.Property(x => x.ClientId).IsRequired();
        builder.Property(x => x.AddressKind).IsRequired().HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(x => x.IsGranted).IsRequired();
        builder.Property(x => x.GrantedAt);
        builder.Property(x => x.RevokedAt);
        builder.Property(x => x.AddressChangedAt);
        builder.Property(x => x.AddressFingerprint).HasMaxLength(FingerprintLength);

        // One answer per client and kind of address; the outbox and the dispatcher look it up by both.
        builder.HasIndex(x => new { x.ClientId, x.AddressKind }).IsUnique();

        // The consent is the client's own data and goes with the client.
        builder.HasOne<Client>()
            .WithMany()
            .HasForeignKey(x => x.ClientId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
