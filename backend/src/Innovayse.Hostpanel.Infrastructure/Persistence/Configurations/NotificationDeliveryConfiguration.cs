using Innovayse.Hostpanel.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core configuration for the <see cref="NotificationDelivery"/> aggregate, the notification channel outbox.</summary>
public sealed class NotificationDeliveryConfiguration : IEntityTypeConfiguration<NotificationDelivery>
{
    /// <summary>Column width for the plugin id.</summary>
    private const int PluginIdLength = 100;

    /// <summary>Column width for a status name stored as text.</summary>
    private const int EnumNameLength = 20;

    /// <summary>Configures the <c>NotificationDeliveries</c> table mapping.</summary>
    /// <param name="builder">The entity type builder.</param>
    public void Configure(EntityTypeBuilder<NotificationDelivery> builder)
    {
        builder.HasKey(x => x.Id);

        // Two dispatchers that read the same due row cannot both claim it: the second save is a concurrency conflict.
        builder.UseXminConcurrencyToken();

        builder.Property(x => x.EventId).IsRequired().HasMaxLength(NotificationDelivery.EventIdMaxLength);
        builder.Property(x => x.PluginId).IsRequired().HasMaxLength(PluginIdLength);
        builder.Property(x => x.Kind).IsRequired().HasMaxLength(NotificationDelivery.KindMaxLength);
        builder.Property(x => x.Locale).IsRequired().HasMaxLength(NotificationDelivery.LocaleMaxLength);
        builder.Property(x => x.Audience).IsRequired().HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(x => x.ClientId);
        builder.Property(x => x.AddressKind).HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(x => x.Text).IsRequired().HasMaxLength(NotificationDelivery.TextMaxLength);
        builder.Property(x => x.Reference).HasMaxLength(NotificationDelivery.ReferenceMaxLength);
        builder.Property(x => x.AdminPath).HasMaxLength(NotificationDelivery.AdminPathMaxLength);
        builder.Property(x => x.OccurredAt).IsRequired();
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(EnumNameLength);
        builder.Property(x => x.Attempts).IsRequired();
        builder.Property(x => x.NextAttemptAt).IsRequired();
        builder.Property(x => x.LastErrorCode).HasMaxLength(NotificationDelivery.ErrorCodeMaxLength);
        builder.Property(x => x.CompletedAt);
        builder.Property(x => x.CreatedAt).IsRequired();

        // One channel is told about one event once: an event handled twice finds the row instead of writing another.
        builder.HasIndex(x => new { x.EventId, x.PluginId }).IsUnique();

        // The dispatcher's read (NotificationDelivery.DueFilter).
        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });

        // The admin delivery history, newest first, filtered by channel and status.
        builder.HasIndex(x => new { x.PluginId, x.Status, x.CreatedAt });
    }
}
