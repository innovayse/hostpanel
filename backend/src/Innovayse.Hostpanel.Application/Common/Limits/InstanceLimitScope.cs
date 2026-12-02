using Microsoft.EntityFrameworkCore.Storage;

namespace Innovayse.Hostpanel.Application.Common.Limits;

/// <summary>
/// One create that is checked against an instance limit: while it is open, no other create of the same resource can pass the
/// check, so the count read and the row saved afterwards cannot interleave with another caller's.
/// </summary>
/// <remarks>
/// With no limit set the scope holds nothing (no transaction, no lock) and never reports the limit as reached. Disposing a
/// scope that was not committed rolls its transaction back, so a refusal or a failure leaves nothing behind.
/// </remarks>
public sealed class InstanceLimitScope : IAsyncDisposable
{
    /// <summary>The transaction that holds the lock, or <see langword="null"/> when no limit is set.</summary>
    private readonly IDbContextTransaction? _transaction;

    /// <summary>Initializes a new instance of the <see cref="InstanceLimitScope"/> class.</summary>
    /// <param name="transaction">The transaction that holds the lock, or <see langword="null"/> when no limit is set.</param>
    /// <param name="isReached">Whether the resource is already at its limit.</param>
    /// <param name="errorCode">The code a refused create answers with.</param>
    internal InstanceLimitScope(IDbContextTransaction? transaction, bool isReached, string errorCode)
    {
        _transaction = transaction;
        IsReached = isReached;
        ErrorCode = errorCode;
    }

    /// <summary>Gets a value indicating whether the resource is at its limit, so one more must be refused.</summary>
    public bool IsReached { get; }

    /// <summary>Gets the error code a refused create answers with.</summary>
    public string ErrorCode { get; }

    /// <summary>Commits the transaction, so the row this create saved is visible to the next caller's count and the lock is released.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes once the commit is done; at once when no limit is set.</returns>
    public Task CommitAsync(CancellationToken ct) => _transaction is null ? Task.CompletedTask : _transaction.CommitAsync(ct);

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => _transaction is null ? ValueTask.CompletedTask : _transaction.DisposeAsync();
}
