using Innovayse.Hostpanel.Domain.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core table and column configuration for <see cref="ExternalLogin"/>.</summary>
public sealed class ExternalLoginConfiguration : IEntityTypeConfiguration<ExternalLogin>
{
    /// <summary>The unique index on provider and subject: one identity belongs to one account.</summary>
    public const string SubjectIndex = "IX_ExternalLogins_ProviderKey_Subject";

    /// <summary>The unique index on account and provider: an account links one identity per provider.</summary>
    public const string UserProviderIndex = "IX_ExternalLogins_UserId_ProviderKey";

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<ExternalLogin> builder)
    {
        builder.HasKey(x => x.Id);

        builder.Property(x => x.UserId).IsRequired().HasMaxLength(ExternalLogin.MaxUserIdLength);
        builder.Property(x => x.ProviderKey).IsRequired().HasMaxLength(ExternalLogin.MaxProviderKeyLength);
        builder.Property(x => x.Subject).IsRequired().HasMaxLength(ExternalLogin.MaxSubjectLength);
        builder.Property(x => x.EmailAtLink).HasMaxLength(ExternalLogin.MaxEmailLength);
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.HasIndex(x => new { x.ProviderKey, x.Subject }).IsUnique().HasDatabaseName(SubjectIndex);
        builder.HasIndex(x => new { x.UserId, x.ProviderKey }).IsUnique().HasDatabaseName(UserProviderIndex);
    }
}
