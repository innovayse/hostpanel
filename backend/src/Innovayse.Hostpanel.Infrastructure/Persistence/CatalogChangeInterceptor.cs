using System.Data.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Innovayse.Hostpanel.Infrastructure.Persistence;

/// <summary>
/// Raises the public catalogue version once a change to what the storefront lists has committed:
/// products, their prices, groups and specification lines, and the currencies they are sold in.
/// </summary>
/// <remarks>
/// Watching the saved rows covers every writer, whichever use case or job it is. As in
/// <see cref="DomainEventDispatchInterceptor"/>, only the asynchronous save and commit are intercepted.
/// </remarks>
public sealed class CatalogChangeInterceptor : SaveChangesInterceptor, IDbTransactionInterceptor
{
    /// <summary>Every registered stamp; none when the portal has no Redis.</summary>
    private readonly IEnumerable<ICatalogVersionStamp> _stamps;

    /// <summary>Whether the save in flight writes catalogue rows.</summary>
    private bool _saving;

    /// <summary>Whether catalogue rows were written into a transaction that has not committed yet.</summary>
    private bool _awaitingCommit;

    /// <summary>Initializes a new instance of the <see cref="CatalogChangeInterceptor"/> class.</summary>
    /// <param name="stamps">Every registered stamp.</param>
    public CatalogChangeInterceptor(IEnumerable<ICatalogVersionStamp> stamps)
    {
        _stamps = stamps;
    }

    /// <inheritdoc/>
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        _saving = eventData.Context is { } context && context.ChangeTracker.Entries().Any(entry =>
            entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
            && entry.Entity is Product or ProductPrice or ProductGroup or ProductFeature or Domain.Billing.Currency);
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (!_saving)
        {
            return result;
        }

        _saving = false;
        if (eventData.Context?.Database.CurrentTransaction is not null)
        {
            _awaitingCommit = true;
            return result;
        }

        await RaiseAsync();
        return result;
    }

    /// <inheritdoc/>
    public ValueTask<DbTransaction> TransactionStartedAsync(
        DbConnection connection,
        TransactionEndEventData eventData,
        DbTransaction result,
        CancellationToken cancellationToken = default)
    {
        // A transaction disposed without commit or rollback reports neither; what it held never committed.
        _awaitingCommit = false;
        return ValueTask.FromResult(result);
    }

    /// <inheritdoc/>
    public async Task TransactionCommittedAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (!_awaitingCommit)
        {
            return;
        }

        _awaitingCommit = false;
        await RaiseAsync();
    }

    /// <inheritdoc/>
    public Task TransactionRolledBackAsync(
        DbTransaction transaction,
        TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        _awaitingCommit = false;
        return Task.CompletedTask;
    }

    /// <summary>Raises every registered stamp.</summary>
    /// <returns>A task that completes once each is raised.</returns>
    private async Task RaiseAsync()
    {
        foreach (var stamp in _stamps)
        {
            // Not the save's token: the change is committed, so a cancelled request must still announce it.
            await stamp.RaiseAsync(CancellationToken.None);
        }
    }
}
