using System.Text.Json;
using System.Text.Json.Serialization;
using Innovayse.Hostpanel.Domain.Certificates;
using Innovayse.Hostpanel.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Innovayse.Hostpanel.Infrastructure.Persistence.Configurations;

/// <summary>EF Core table configuration for <see cref="CertificateOrder"/>.</summary>
public sealed class CertificateOrderConfiguration : IEntityTypeConfiguration<CertificateOrder>
{
    /// <summary>Column width for a status or a method name stored as text.</summary>
    private const int EnumLength = 30;

    /// <summary>How the jsonb columns are written: enum values by name, so a reordered enum never changes what a stored row means.</summary>
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    /// <summary>Compares two name lists by content and order.</summary>
    private static readonly ValueComparer<IReadOnlyList<string>> NamesComparer = new(
        (a, b) => a == null ? b == null : b != null && a.SequenceEqual(b),
        v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
        v => v.ToList());

    /// <summary>Compares two step lists by content and order.</summary>
    private static readonly ValueComparer<IReadOnlyList<CertificateValidationStep>> StepsComparer = new(
        (a, b) => a == null ? b == null : b != null && a.SequenceEqual(b),
        v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
        v => v.ToList());

    /// <summary>Compares two approver maps by content.</summary>
    private static readonly ValueComparer<IReadOnlyDictionary<string, string>?> ApproversComparer = new(
        (a, b) => ApproversEqual(a, b),
        v => v == null ? 0 : v.OrderBy(entry => entry.Key, StringComparer.Ordinal).Aggregate(0, (hash, entry) => HashCode.Combine(hash, entry.Key, entry.Value)),
        v => v == null ? null : new Dictionary<string, string>(v, StringComparer.Ordinal));

    /// <summary>Compares two pending reissue requests by their stored form, so a change inside a list or a map is detected.</summary>
    private static readonly ValueComparer<CertificateRequestDetails?> PendingRequestComparer = new(
        (a, b) => JsonSerializer.Serialize(a, Json) == JsonSerializer.Serialize(b, Json),
        v => JsonSerializer.Serialize(v, Json).GetHashCode(StringComparison.Ordinal),
        v => v == null ? null : JsonSerializer.Deserialize<CertificateRequestDetails>(JsonSerializer.Serialize(v, Json), Json));

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<CertificateOrder> builder)
    {
        builder.HasKey(x => x.Id);

        // Optimistic concurrency on PostgreSQL's system xmin column, mapped as on ClientService: a client's submit, reissue or renewal
        // and the polling job may read one order at once, and each saves its move before it calls the authority, so only the first
        // save wins and a second order or renewal is never placed. xmin is a system column: no migration adds it.
        builder.UseXminConcurrencyToken();

        // One certificate per service, and one order per host reference: the reference is the plugin's idempotency key.
        builder.Property(x => x.ServiceId).IsRequired();
        builder.HasIndex(x => x.ServiceId).IsUnique();
        builder.HasOne<ClientService>().WithMany().HasForeignKey(x => x.ServiceId).OnDelete(DeleteBehavior.Cascade);
        builder.Property(x => x.ServiceReference).IsRequired().HasMaxLength(CertificateOrder.MaxReferenceLength);
        builder.HasIndex(x => x.ServiceReference).IsUnique();

        builder.Property(x => x.ServerId).IsRequired();
        builder.Property(x => x.ProductCode).IsRequired().HasMaxLength(CertificateOrder.MaxReferenceLength);
        builder.Property(x => x.TermMonths).IsRequired();
        builder.Property(x => x.ProvisioningRef).HasMaxLength(CertificateOrder.MaxReferenceLength);
        builder.Property(x => x.PreviousProvisioningRef).HasMaxLength(CertificateOrder.MaxReferenceLength);
        builder.Property(x => x.Status).IsRequired().HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(x => x.CsrPem).HasMaxLength(CertificateOrder.MaxCsrLength);
        builder.Property(x => x.CommonName).HasMaxLength(CertificateOrder.MaxNameLength);
        builder.Property(x => x.DcvMethod).HasConversion<string>().HasMaxLength(EnumLength);
        builder.Property(x => x.ApproverEmail).HasMaxLength(CertificateOrder.MaxEmailLength);
        builder.Property(x => x.CertificatePem).HasMaxLength(CertificateOrder.MaxPemLength);
        builder.Property(x => x.ChainPem).HasMaxLength(CertificateOrder.MaxPemLength);
        builder.Property(x => x.SerialNumber).HasMaxLength(CertificateOrder.MaxReferenceLength);
        builder.Property(x => x.FailureCode).HasMaxLength(CertificateOrder.MaxFailureCodeLength);
        builder.Property(x => x.CreatedAt).IsRequired();

        builder.Property(x => x.Sans)
            .HasColumnType("jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, Json),
                v => JsonSerializer.Deserialize<List<string>>(v, Json) ?? new List<string>(),
                NamesComparer)
            .HasField("_sans")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();

        builder.Property(x => x.ValidationSteps)
            .HasColumnType("jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, Json),
                v => JsonSerializer.Deserialize<List<CertificateValidationStep>>(v, Json) ?? new List<CertificateValidationStep>(),
                StepsComparer)
            .HasField("_validationSteps")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .IsRequired();

        // The approver address per name for e-mail validation: personal data, kept next to the order it was given for.
        builder.Property(x => x.ApproverEmails)
            .HasColumnType("jsonb")
            .HasConversion(
                v => v == null ? null : JsonSerializer.Serialize(v, Json),
                v => v == null ? null : JsonSerializer.Deserialize<Dictionary<string, string>>(v, Json),
                ApproversComparer)
            .HasField("_approverEmails")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // Personal data of an organization or extended validation order, kept as one value next to the order it was given for.
        builder.Property(x => x.Organization)
            .HasColumnType("jsonb")
            .HasConversion(
                v => v == null ? null : JsonSerializer.Serialize(v, Json),
                v => v == null ? null : JsonSerializer.Deserialize<CertificateOrganization>(v, Json));

        // The request of a reissue whose outcome is not recorded yet, saved with its claim: personal data (the CSR, the approver
        // addresses), kept only until the reissue resolves.
        builder.Property(x => x.PendingReissueRequest)
            .HasColumnType("jsonb")
            .HasConversion(
                v => v == null ? null : JsonSerializer.Serialize(v, Json),
                v => v == null ? null : JsonSerializer.Deserialize<CertificateRequestDetails>(v, Json),
                PendingRequestComparer);

        // The paid invoice line of the latest paid renewal, and whether that renewal waits for a running reissue to resolve.
        builder.Property(x => x.RenewalInvoiceItemId);
        builder.Property(x => x.IsRenewalDue).IsRequired();

        // The background job reads the orders due for a question by status and time.
        builder.HasIndex(x => new { x.Status, x.NextCheckAt });

        builder.Ignore(x => x.IsInProgress);
        builder.Ignore(x => x.HasCertificate);
        builder.Ignore(x => x.CanStartDueRenewal);
    }

    /// <summary>Whether two approver maps hold the same names with the same addresses; kept out of the comparer's expression tree.</summary>
    /// <param name="a">One map, or <see langword="null"/>.</param>
    /// <param name="b">The other map, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when both are null or both hold the same entries.</returns>
    private static bool ApproversEqual(IReadOnlyDictionary<string, string>? a, IReadOnlyDictionary<string, string>? b)
    {
        if (a is null || b is null)
        {
            return a is null && b is null;
        }

        return a.Count == b.Count
            && a.All(entry => b.TryGetValue(entry.Key, out var other) && string.Equals(other, entry.Value, StringComparison.Ordinal));
    }
}
