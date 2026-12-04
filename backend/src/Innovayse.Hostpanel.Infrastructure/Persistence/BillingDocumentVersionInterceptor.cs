using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Innovayse.Hostpanel.Infrastructure.Persistence;

/// <summary>
/// Stamps <see cref="Invoice.UpdatedAt"/> and <see cref="CreditNote.UpdatedAt"/> on every save that inserts or changes the
/// document, its lines or (for an invoice) its transactions. The stamp is the version of the document an accounting plugin
/// receives (<c>BillingDocument.Version</c> is its ticks) and the moment the paged read filters <c>ChangedSince</c> on.
/// </summary>
/// <remarks>
/// <para>
/// The stamp is strictly later than the one it replaces: the clock's moment cut to whole microseconds (what the column
/// keeps), or one microsecond after the old stamp when the clock has not moved past it. So the version grows with every
/// saved change of one document even when two saves fall in the same microsecond or the clock steps back, and the value
/// in memory is the value read back.
/// </para>
/// <para>
/// A change of a line or a transaction alone marks the document itself changed, as a change inside an aggregate is a change
/// of the aggregate; the document's concurrency token then guards it too. It runs whatever the domain event gate says: the
/// version describes the data, not what is announced. It must be registered before the accounting event interceptor,
/// which reads the stamp, and before <see cref="AuditableEntityInterceptor"/>, which then leaves the stamp alone.
/// </para>
/// </remarks>
public sealed class BillingDocumentVersionInterceptor : SaveChangesInterceptor
{
    /// <summary>Ticks in one microsecond, the precision of a Postgres <c>timestamptz</c>.</summary>
    private const long TicksPerMicrosecond = TimeSpan.TicksPerMillisecond / 1000;

    /// <summary>The clock the stamps are read from.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes a new instance of the <see cref="BillingDocumentVersionInterceptor"/> class.</summary>
    /// <param name="clock">The clock the stamps are read from.</param>
    public BillingDocumentVersionInterceptor(IClock clock)
    {
        _clock = clock;
    }

    /// <inheritdoc/>
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            Stamp(eventData.Context);
        }

        return result;
    }

    /// <inheritdoc/>
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            Stamp(eventData.Context);
        }

        return ValueTask.FromResult(result);
    }

    /// <summary>
    /// The version a change saved at <paramref name="now"/> gives a document whose current stamp is <paramref name="previous"/>:
    /// <paramref name="now"/> cut to whole microseconds, or one microsecond after <paramref name="previous"/> when that is later.
    /// </summary>
    /// <param name="previous">The stamp the document carries now; <see langword="default"/> for a new document.</param>
    /// <param name="now">The clock's moment (UTC).</param>
    /// <returns>The new stamp, strictly later than <paramref name="previous"/>.</returns>
    internal static DateTimeOffset NextStamp(DateTimeOffset previous, DateTimeOffset now)
    {
        var utc = now.ToUniversalTime();
        var cut = new DateTimeOffset(utc.UtcTicks - (utc.UtcTicks % TicksPerMicrosecond), TimeSpan.Zero);
        var after = previous == default ? cut : previous.ToUniversalTime().AddTicks(TicksPerMicrosecond);
        return cut > after ? cut : after;
    }

    /// <summary>Stamps every invoice and credit note the save inserts or changes, directly or through a line or transaction.</summary>
    /// <param name="context">The context being saved.</param>
    private void Stamp(DbContext context)
    {
        context.ChangeTracker.DetectChanges();
        var now = _clock.UtcNow;

        var invoiceIds = context.ChangeTracker.Entries<InvoiceItem>()
            .Where(IsWritten)
            .Select(e => e.Property(i => i.InvoiceId).CurrentValue)
            .Concat(context.ChangeTracker.Entries<InvoiceTransaction>()
                .Where(IsWritten)
                .Select(e => e.Property(t => t.InvoiceId).CurrentValue))
            .ToHashSet();
        foreach (var entry in context.ChangeTracker.Entries<Invoice>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified
                || (entry.State == EntityState.Unchanged && invoiceIds.Contains(entry.Property(i => i.Id).CurrentValue)))
            {
                StampEntry(entry.Property(i => i.UpdatedAt), now);
            }
        }

        var noteIds = context.ChangeTracker.Entries<CreditNoteItem>()
            .Where(IsWritten)
            .Select(e => e.Property(i => i.CreditNoteId).CurrentValue)
            .ToHashSet();
        foreach (var entry in context.ChangeTracker.Entries<CreditNote>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified
                || (entry.State == EntityState.Unchanged && noteIds.Contains(entry.Property(n => n.Id).CurrentValue)))
            {
                StampEntry(entry.Property(n => n.UpdatedAt), now);
            }
        }
    }

    /// <summary>Tells whether the save writes a row: inserts, updates or deletes it.</summary>
    /// <param name="entry">The tracked entry.</param>
    /// <returns><see langword="true"/> for an added, modified or deleted entry.</returns>
    private static bool IsWritten(EntityEntry entry) =>
        entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted;

    /// <summary>Writes the next stamp onto a document's <c>UpdatedAt</c>, which also marks an unchanged document modified.</summary>
    /// <param name="property">The document's <c>UpdatedAt</c> property entry.</param>
    /// <param name="now">The clock's moment (UTC).</param>
    private static void StampEntry(PropertyEntry<Invoice, DateTimeOffset> property, DateTimeOffset now) =>
        property.CurrentValue = NextStamp(property.OriginalValue, now);

    /// <summary>Writes the next stamp onto a credit note's <c>UpdatedAt</c>, which also marks an unchanged note modified.</summary>
    /// <param name="property">The note's <c>UpdatedAt</c> property entry.</param>
    /// <param name="now">The clock's moment (UTC).</param>
    private static void StampEntry(PropertyEntry<CreditNote, DateTimeOffset> property, DateTimeOffset now) =>
        property.CurrentValue = NextStamp(property.OriginalValue, now);
}
