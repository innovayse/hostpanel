using Innovayse.Hostpanel.Domain.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core table and column configuration for <see cref="ExternalSignInAttempt"/>.</summary>
public sealed class ExternalSignInAttemptConfiguration : IEntityTypeConfiguration<ExternalSignInAttempt>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<ExternalSignInAttempt> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.StateHash).IsRequired().HasMaxLength(ExternalSignInAttempt.HashLength);
        builder.Property(x => x.Nonce).IsRequired().HasMaxLength(ExternalSignInAttempt.MaxNonceLength);
        builder.Property(x => x.ProtectedCodeVerifier).IsRequired().HasMaxLength(ExternalSignInAttempt.MaxProtectedVerifierLength);
        builder.Property(x => x.ProviderKey).IsRequired().HasMaxLength(ExternalLogin.MaxProviderKeyLength);
        builder.Property(x => x.Purpose).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.LinkUserId).HasMaxLength(ExternalLogin.MaxUserIdLength);
        builder.Property(x => x.BindingHash).IsRequired().HasMaxLength(ExternalSignInAttempt.HashLength);
        builder.Property(x => x.ReturnPath).HasMaxLength(ExternalSignInAttempt.MaxReturnPathLength);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.ExpiresAt).IsRequired();

        // A state is looked up by its hash, and two attempts never share one.
        builder.HasIndex(x => x.StateHash).IsUnique().HasDatabaseName("IX_ExternalSignInAttempts_StateHash");

        // Serves the removal of expired attempts.
        builder.HasIndex(x => x.ExpiresAt).HasDatabaseName("IX_ExternalSignInAttempts_ExpiresAt");
    }
}
