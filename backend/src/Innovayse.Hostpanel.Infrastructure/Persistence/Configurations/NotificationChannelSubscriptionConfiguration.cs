using Innovayse.Hostpanel.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for <see cref="NotificationChannelSubscription"/>: what staff chose for each channel.</summary>
public sealed class NotificationChannelSubscriptionConfiguration : IEntityTypeConfiguration<NotificationChannelSubscription>
{
    /// <summary>Column width for the locale.</summary>
    private const int LocaleLength = 16;

    /// <summary>Column width for an address kind name stored as text.</summary>
    private const int EnumNameLength = 20;

    /// <summary>Configures the <c>NotificationChannelSubscriptions</c> table mapping.</summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<NotificationChannelSubscription> builder)
    {
        builder.HasKey(x => x.Id);
        builder.UseXminConcurrencyToken();

        builder.Property(x => x.PluginId).IsRequired().HasMaxLength(NotificationChannelSubscription.PluginIdMaxLength);
        builder.Property(x => x.Locale).IsRequired().HasMaxLength(LocaleLength);

        // A text[] column: the outbox asks which channels receive a kind with an array containment test.
        builder.Property(x => x.EventKinds).IsRequired();

        // Which of a client's addresses the channel reaches, by name; null when it sends nothing to clients.
        builder.Property(x => x.ClientAddressKind).HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(x => x.ClientEventKinds).IsRequired();

        builder.HasIndex(x => x.PluginId).IsUnique();
    }
}
