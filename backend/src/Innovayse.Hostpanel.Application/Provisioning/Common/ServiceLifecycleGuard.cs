using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// Keeps at most one lifecycle call (create, change of package, reinstall or rebuild, suspend, unsuspend, terminate) of a service in
/// flight at a time, across every instance of the application. A provider plugin finds what an earlier create made by the name the host
/// stored before the call, and no vendor takes an idempotency key: two creates of one service at the same moment would both miss that
/// lookup and leave two billed servers. The guard is what makes the stored name a safe idempotency key.
/// </summary>
/// <remarks>
/// <para>
/// The guard is the shared lease record (<see cref="IJobLease"/>, the <c>JobRuns</c> table whose rows carry PostgreSQL's <c>xmin</c> as
/// their concurrency token), keyed by the service, so of two callers that try at the same moment exactly one holds the service and the
/// other is answered at once with the busy outcome its caller chose, without any call reaching the provider.
/// </para>
/// <para>
/// The lease is given back the moment the call ends, success or failure, with no cool-down: the next caller re-reads the service and
/// sees what the first one did (an activated service is no longer Pending). An instance that dies in the middle of the call never gives
/// it back, and the lease runs out on its own after <see cref="InFlight"/>.
/// </para>
/// <para>
/// The guard is not re-entrant: a guarded call must not invoke another guarded call of the same service, which would answer busy.
/// Contains nothing specific to any provider.
/// </para>
/// </remarks>
public sealed class ServiceLifecycleGuard
{
    /// <summary>
    /// How long a call holds the service if its instance never gives it back (a crash in the middle of the call). Longer than any
    /// provider call is allowed to run, so a slow but live create is never overtaken by a second one.
    /// </summary>
    public static readonly TimeSpan InFlight = TimeSpan.FromMinutes(30);

    /// <summary>The shared lease record.</summary>
    private readonly IJobLease _lease;

    /// <summary>The clock the lease moments are read from.</summary>
    private readonly IClock _clock;

    /// <summary>Where a lease that could not be given back is logged.</summary>
    private readonly ILogger<ServiceLifecycleGuard> _logger;

    /// <summary>Initializes a new instance of the <see cref="ServiceLifecycleGuard"/> class.</summary>
    /// <param name="lease">The shared lease record.</param>
    /// <param name="clock">The clock the lease moments are read from.</param>
    /// <param name="logger">Where a lease that could not be given back is logged.</param>
    public ServiceLifecycleGuard(IJobLease lease, IClock clock, ILogger<ServiceLifecycleGuard> logger)
    {
        _lease = lease;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Runs a lifecycle call of the service when no other one runs, and frees the service when it ends.</summary>
    /// <typeparam name="TResult">The call's outcome type.</typeparam>
    /// <param name="serviceId">The service acted on.</param>
    /// <param name="call">The call itself. It reads the service only once the guard is held, so it sees what an earlier call did.</param>
    /// <param name="busy">The outcome answered, without running <paramref name="call"/>, when another call of the service runs.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The call's outcome, or <paramref name="busy"/> when it was not run.</returns>
    public async Task<TResult> RunAsync<TResult>(int serviceId, Func<Task<TResult>> call, TResult busy, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        var key = KeyOf(serviceId);
        var owner = $"{Environment.MachineName}:{Guid.NewGuid():N}";

        // A cancelled caller gives up before the claim is sent, never during it: a save cancelled after the database committed it would
        // leave the service held for the whole lease with no finally to give it back.
        ct.ThrowIfCancellationRequested();
        var decision = await _lease.TryAcquireAsync(new JobLeaseClaim(key, owner, _clock.UtcNow, InFlight), CancellationToken.None);
        if (!decision.Acquired)
        {
            return busy;
        }

        try
        {
            return await call();
        }
        finally
        {
            // Released as a failure with no rest, so the service is free at once whatever happened. Not the request's token: a caller
            // that drops the connection must not leave the service held for the whole lease.
            await ReleaseAsync(serviceId, key, owner);
        }
    }

    /// <summary>
    /// Gives the service back. A release that fails (the database out of reach) is logged and not thrown: it must not replace the call's
    /// own outcome, a provider call that already happened, with an error, and the lease runs out on its own after <see cref="InFlight"/>.
    /// </summary>
    /// <param name="serviceId">The service acted on.</param>
    /// <param name="key">The lease key.</param>
    /// <param name="owner">The holder this call claimed the lease as.</param>
    /// <returns>A task that completes once the release was tried.</returns>
    private async Task ReleaseAsync(int serviceId, string key, string owner)
    {
        try
        {
            await _lease.CompleteAsync(new JobLeaseRelease(key, owner, _clock.UtcNow, Succeeded: false, TimeSpan.Zero), CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex, "The lifecycle lease of service {ServiceId} could not be given back; it expires on its own after {InFlight}.",
                serviceId, InFlight);
        }
    }

    /// <summary>Names the lease of a service's lifecycle calls.</summary>
    /// <param name="serviceId">The service.</param>
    /// <returns>The lease key, distinct from every recurring job's name and from <see cref="ServiceWipeGuard.KeyOf"/>.</returns>
    public static string KeyOf(int serviceId) => $"service-lifecycle:{serviceId}";
}
