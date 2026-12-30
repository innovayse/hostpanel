using System.Text.Json;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Hostpanel.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core table and column configuration for <see cref="Product"/>.</summary>
public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    /// <summary>
    /// Compares two id lists (images, locations) by content and order: the list is stored as one jsonb value, so without it EF would compare
    /// references and miss a list changed in place.
    /// </summary>
    private static readonly ValueComparer<IReadOnlyList<string>> IdListComparer = new(
        (a, b) => a == null ? b == null : b != null && a.SequenceEqual(b),
        v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
        v => v.ToList());

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.HasKey(x => x.Id);
        builder.Property(x => x.GroupId).IsRequired();
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);
        builder.Property(x => x.Website).HasMaxLength(Product.WebsiteMaxLength);
        builder.Property(x => x.Slug).HasMaxLength(200);
        builder.Property(x => x.PackageName).HasMaxLength(100);

        // The virtual server image: null for a product that names none, which is what every row that existed before the column holds.
        builder.Property(x => x.ImageId).HasMaxLength(Product.ImageIdMaxLength);
        builder.Property(x => x.LicenceProductId).HasMaxLength(Product.LicenceProductIdMaxLength);

        // jsonb list of the image ids a client may rebuild from; empty allows every image the platform lists, which is also what the
        // rows that existed before the column get from the default.
        builder.Property(x => x.RebuildImageIds)
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null)
                     ?? new List<string>(),
                IdListComparer)
            .HasField("_rebuildImageIds")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // jsonb list of the location ids a virtual server may be created in: empty leaves it to the platform's default (also what
        // rows that existed before the column get), one fixes it, more lets the client choose at order time.
        builder.Property(x => x.LocationIds)
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null)
                     ?? new List<string>(),
                IdListComparer)
            .HasField("_locationIds")
            .UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Property(x => x.Type).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.MonthlyPrice).IsRequired().HasColumnType("numeric(18,4)");
        builder.Property(x => x.AnnualPrice).IsRequired().HasColumnType("numeric(18,4)");
        builder.Property(x => x.ServerGroupId).IsRequired(false);
        builder.Property(x => x.IsFeatured).IsRequired();
        builder.Property(x => x.SortOrder).IsRequired();
        builder.Property(x => x.CreatedAt).IsRequired();

        // A SKU names one product only, so it is unique; most products have none, and the filter keeps
        // every product without one out of the index instead of making them collide on null.
        builder.Property(x => x.Sku).HasMaxLength(ProductSku.MaxLength);
        builder.HasIndex(x => x.Sku)
            .IsUnique()
            .HasFilter("\"Sku\" IS NOT NULL");

        // The metadata bag is a JSON object the domain has already validated; jsonb keeps it queryable.
        builder.Property(x => x.Metadata).HasColumnType("jsonb");

        // The default fills the column on rows that existed before it. The sentinel is a value the domain
        // never holds, so EF always writes the product's own grace period: with the CLR default 0 as the
        // sentinel, a product saved with no grace period at all would silently get the database's 7.
        builder.Property(x => x.GracePeriodDays)
            .IsRequired()
            .HasDefaultValue(Product.DefaultGracePeriodDays)
            .HasSentinel(int.MinValue);

        // Existing products are not electronic services until an operator says so.
        builder.Property(x => x.IsDigitalService).IsRequired().HasDefaultValue(false);

        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Products_GracePeriodDays",
            $"\"GracePeriodDays\" BETWEEN {Product.MinGracePeriodDays} AND {Product.MaxGracePeriodDays}"));

        // Free-trial settings. The defaults fill the columns of rows that existed before them; the
        // sentinels are values the domain never holds, so EF always writes the product's own settings.
        // The read-only Trial value is built from these columns and is not a column of its own.
        builder.Ignore(x => x.Trial);
        builder.Property(x => x.TrialDays)
            .IsRequired()
            .HasDefaultValue(ProductTrial.DefaultDays)
            .HasSentinel(int.MinValue);
        builder.Property(x => x.TrialGracePeriodDays)
            .IsRequired()
            .HasDefaultValue(ProductTrial.DefaultGracePeriodDays)
            .HasSentinel(int.MinValue);
        builder.Property(x => x.TrialReminderDays)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue(ProductTrial.DefaultReminderDaysText);

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "CK_Products_TrialDays",
                $"\"TrialDays\" BETWEEN {ProductTrial.MinDays} AND {ProductTrial.MaxDays}");
            table.HasCheckConstraint(
                "CK_Products_TrialGracePeriodDays",
                $"\"TrialGracePeriodDays\" BETWEEN {ProductTrial.MinGracePeriodDays} AND {ProductTrial.MaxGracePeriodDays}");
        });

        // Null is unlimited; a stored cap is at least one, as Product.SetMaxActiveServices requires.
        builder.Property(x => x.MaxActiveServices);
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_Products_MaxActiveServices",
            "\"MaxActiveServices\" IS NULL OR \"MaxActiveServices\" >= 1"));

        // Existing rows take false: no product limited a client to one service before the column existed.
        builder.Property(x => x.OnePerClient).IsRequired();
        builder.Property(x => x.PanelOptionsJson).HasMaxLength(ProductPanelOptions.MaxSerializedLength);
        builder.Property(x => x.ClientMayReinstall).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.AllowClientForcePowerOff).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.ProvisionAsReseller).IsRequired().HasDefaultValue(false);
        builder.Property(x => x.IsOneTime).IsRequired().HasDefaultValue(false);

        // A plugin's offer is found by its owner and key, never by the SKU; one product per pair. Plugin ids are at most 64
        // characters, keys at most the SDK's limit.
        builder.Property(x => x.OwnerPluginId).HasMaxLength(64);
        builder.Property(x => x.OfferKey).HasMaxLength(IPluginHostSalesApi.MaxKeyLength);
        builder.Property(x => x.IsOfferRemoved).IsRequired().HasDefaultValue(false);
        builder.HasIndex(x => new { x.OwnerPluginId, x.OfferKey })
            .IsUnique()
            .HasFilter("\"OwnerPluginId\" IS NOT NULL");

        // Per-currency prices. ProductPrice.ProductId is never set in memory, SetPrice leaves it 0,
        // so this foreign key is what stamps it when the product is saved.
        builder.HasMany(x => x.Prices)
            .WithOne()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Cascade);
        // The backing field, not the read-only wrapper, so EF tracks adds and removes.
        builder.Navigation(x => x.Prices)
            .HasField("_prices")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(x => x.DomainEvents);
    }
}
