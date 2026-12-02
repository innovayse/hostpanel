using Innovayse.Hostpanel.Application.Clients.Extensions;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Common.Settings;
using Innovayse.Hostpanel.Application.Products.Extensions;
using Microsoft.Extensions.Options;

namespace Innovayse.Hostpanel.Application.Common.Limits;

/// <summary>
/// Checks the optional instance limits (<see cref="LimitsOptions"/>) before a client or a product is created. Every path that
/// creates one asks it, so the cap cannot be passed by taking another route.
/// </summary>
/// <remarks>
/// The check is race-safe the way the product place limits are: with a limit set, the scope opens a transaction and takes a
/// transaction-scoped advisory lock for the resource before it counts, and the caller commits after it saved its row, so two
/// parallel creates queue and the second counts the first. Without a limit nothing is locked or counted. The rows are counted by the
/// owning modules' own extensions (<c>CountClientsAsync</c>, <c>CountProductsAsync</c>), so this class touches no other module's table.
/// </remarks>
public sealed class InstanceLimitGuard
{
    /// <summary>The name of the advisory lock that serialises the creation of clients.</summary>
    private const string ClientsLockKey = "instance-limit:clients";

    /// <summary>The name of the advisory lock that serialises the creation of products.</summary>
    private const string ProductsLockKey = "instance-limit:products";

    /// <summary>The module's data context.</summary>
    private readonly IHostpanelDbContext _context;

    /// <summary>The configured limits.</summary>
    private readonly IOptions<LimitsOptions> _options;

    /// <summary>Initializes a new instance of the <see cref="InstanceLimitGuard"/> class.</summary>
    /// <param name="context">The module's data context.</param>
    /// <param name="options">The configured limits.</param>
    public InstanceLimitGuard(IHostpanelDbContext context, IOptions<LimitsOptions> options)
    {
        _context = context;
        _options = options;
    }

    /// <summary>
    /// Opens the scope of one client create. Must not run inside another transaction of the same context: a caller that
    /// already holds one takes <see cref="IsClientLimitReachedAsync"/> for an early answer instead.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The scope, to be committed after the client row is saved and disposed in every case.</returns>
    public Task<InstanceLimitScope> EnterClientsAsync(CancellationToken ct) =>
        EnterAsync(_options.Value.MaxClients, ClientsLockKey, HostpanelErrorCodes.INSTANCE_CLIENT_LIMIT_REACHED, () => _context.CountClientsAsync(ct), ct);

    /// <summary>Opens the scope of one product create, as <see cref="EnterClientsAsync"/> does for a client.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The scope, to be committed after the product row is saved and disposed in every case.</returns>
    public Task<InstanceLimitScope> EnterProductsAsync(CancellationToken ct) =>
        EnterAsync(_options.Value.MaxProducts, ProductsLockKey, HostpanelErrorCodes.INSTANCE_PRODUCT_LIMIT_REACHED, () => _context.CountProductsAsync(ct), ct);

    /// <summary>
    /// Whether the client limit is reached right now, without locking: an early answer for a path that must refuse before it
    /// creates anything else (an account), and is checked again, under the lock, where the client row is saved.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when a limit is set and the clients already fill it.</returns>
    public async Task<bool> IsClientLimitReachedAsync(CancellationToken ct) =>
        _options.Value.MaxClients is { } limit && await _context.CountClientsAsync(ct) >= limit;

    /// <summary>Opens a scope: with no limit an empty one, otherwise a transaction holding the resource's lock, with the count read under it.</summary>
    /// <param name="limit">The configured cap, or <see langword="null"/> for none.</param>
    /// <param name="lockKey">The lock that serialises creates of the resource.</param>
    /// <param name="errorCode">The code a refused create answers with.</param>
    /// <param name="count">Counts the rows the resource holds.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The scope.</returns>
    private async Task<InstanceLimitScope> EnterAsync(int? limit, string lockKey, string errorCode, Func<Task<int>> count, CancellationToken ct)
    {
        if (limit is not { } cap)
        {
            return new InstanceLimitScope(null, isReached: false, errorCode);
        }

        var transaction = await _context.BeginTransactionAsync(ct);
        try
        {
            await _context.LockForTransactionAsync(lockKey, ct);
            return new InstanceLimitScope(transaction, await count() >= cap, errorCode);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }
}
