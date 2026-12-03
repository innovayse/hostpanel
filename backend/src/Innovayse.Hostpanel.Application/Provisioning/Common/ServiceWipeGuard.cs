using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Shared.Models;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// Keeps a client from wiping the same service twice at once or again right after: a reinstall of a hosting account and a rebuild of a
/// virtual server both erase everything on it, so a double click or a second tab must not start a second wipe while the first runs.
/// </summary>
/// <remarks>
/// The guard is the shared lease record every instance of the application reads (<see cref="IJobLease"/>), keyed by the service, so it
/// holds across instances. While a wipe runs the lease is held for at most <see cref="InFlight"/>; a wipe that succeeded keeps the
/// service closed for <see cref="CoolDown"/>, and one that failed frees it at once so the client can try again.
/// </remarks>
public sealed class ServiceWipeGuard
{
    /// <summary>How long a wipe holds the service if its instance never gives it back (a crash in the middle of the call).</summary>
    public static readonly TimeSpan InFlight = TimeSpan.FromMinutes(15);

    /// <summary>How long a successful wipe keeps the service closed to another one.</summary>
    public static readonly TimeSpan CoolDown = TimeSpan.FromMinutes(5);

    /// <summary>The shared lease record.</summary>
    private readonly IJobLease _lease;

    /// <summary>The clock the lease moments are read from.</summary>
    private readonly IClock _clock;

    /// <summary>Initializes a new instance of the <see cref="ServiceWipeGuard"/> class.</summary>
    /// <param name="lease">The shared lease record.</param>
    /// <param name="clock">The clock the lease moments are read from.</param>
    public ServiceWipeGuard(IJobLease lease, IClock clock)
    {
        _lease = lease;
        _clock = clock;
    }

    /// <summary>
    /// Runs a wipe of the service when no other wipe of it runs or has just finished, and records how it ended.
    /// </summary>
    /// <typeparam name="TResult">The wipe's outcome type.</typeparam>
    /// <param name="serviceId">The service that is wiped.</param>
    /// <param name="wipe">The wipe itself.</param>
    /// <param name="busy">The outcome answered when the service is held by another wipe.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The wipe's outcome, or <paramref name="busy"/> when it was not run.</returns>
    public async Task<TResult> RunAsync<TResult>(int serviceId, Func<Task<TResult>> wipe, TResult busy, CancellationToken ct)
        where TResult : Result
    {
        ArgumentNullException.ThrowIfNull(wipe);

        var key = KeyOf(serviceId);
        var owner = $"{Environment.MachineName}:{Guid.NewGuid():N}";
        var decision = await _lease.TryAcquireAsync(new JobLeaseClaim(key, owner, _clock.UtcNow, InFlight), ct);
        if (!decision.Acquired)
        {
            return busy;
        }

        var succeeded = false;
        try
        {
            var outcome = await wipe();
            succeeded = outcome.IsSuccess;
            return outcome;
        }
        finally
        {
            // Not the request's token: a client that drops the connection must not leave the service held for the whole lease.
            await _lease.CompleteAsync(new JobLeaseRelease(key, owner, _clock.UtcNow, succeeded, CoolDown), CancellationToken.None);
        }
    }

    /// <summary>Names the lease of a service's wipes.</summary>
    /// <param name="serviceId">The service.</param>
    /// <returns>The lease key, distinct from every recurring job's name.</returns>
    public static string KeyOf(int serviceId) => $"service-wipe:{serviceId}";
}
