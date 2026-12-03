using Innovayse.Hostpanel.Application.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Commands.ChangePackage;
using Innovayse.Hostpanel.Application.Provisioning.Commands.ReinstallService;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Shared.Models;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace Innovayse.Hostpanel.Integration.Tests.Provisioning;

/// <summary>
/// Tests for <see cref="ServiceLifecycleGuard"/>: at most one lifecycle call of a service is in flight at a time, across scopes (and so
/// across instances, which share the lease table), the service is freed the moment a call ends, and a crashed holder's lease expires.
/// </summary>
public sealed class ServiceLifecycleGuardTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>
{
    /// <summary>The outcome a refused call answers.</summary>
    private static readonly Result Busy = Result.FailureCode(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING);

    /// <summary>A second call of the same service while the first is in flight is refused without being run.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RunAsync_WhileACallIsInFlight_RefusesASecondOneWithoutRunningItAsync()
    {
        using var scope = factory.Services.CreateScope();
        var guard = scope.ServiceProvider.GetRequiredService<ServiceLifecycleGuard>();
        var serviceId = Random.Shared.Next(1_000_000, int.MaxValue);
        var secondRan = false;

        var outcome = await guard.RunAsync(
            serviceId,
            async () =>
            {
                using var inner = factory.Services.CreateScope();
                return await inner.ServiceProvider.GetRequiredService<ServiceLifecycleGuard>().RunAsync(
                    serviceId,
                    () =>
                    {
                        secondRan = true;
                        return Task.FromResult(Result.Success());
                    },
                    Busy,
                    CancellationToken.None);
            },
            Busy,
            CancellationToken.None);

        outcome.ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING);
        secondRan.Should().BeFalse();
    }

    /// <summary>Two calls started at the same moment from two scopes: exactly one runs.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RunAsync_TwoConcurrentCalls_ExactlyOneRunsAsync()
    {
        var serviceId = Random.Shared.Next(1_000_000, int.MaxValue);
        var ran = 0;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<Result> CallAsync()
        {
            using var scope = factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ServiceLifecycleGuard>().RunAsync(
                serviceId,
                async () =>
                {
                    Interlocked.Increment(ref ran);
                    await release.Task;
                    return Result.Success();
                },
                Busy,
                CancellationToken.None);
        }

        var first = Task.Run(CallAsync);
        var second = Task.Run(CallAsync);

        // The loser answers at once; the winner waits for the release.
        var loser = await Task.WhenAny(first, second);
        release.SetResult();
        var outcomes = await Task.WhenAll(first, second);

        (await loser).ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING);
        outcomes.Count(o => o.IsSuccess).Should().Be(1);
        ran.Should().Be(1);
    }

    /// <summary>The service is free again the moment a call ends, whether it succeeded, failed or threw: there is no cool-down.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RunAsync_AfterACallEnds_FreesTheServiceAtOnceAsync()
    {
        using var scope = factory.Services.CreateScope();
        var guard = scope.ServiceProvider.GetRequiredService<ServiceLifecycleGuard>();
        var serviceId = Random.Shared.Next(1_000_000, int.MaxValue);

        (await guard.RunAsync(serviceId, () => Task.FromResult(Result.Success()), Busy, CancellationToken.None)).IsSuccess.Should().BeTrue();
        (await guard.RunAsync(serviceId, () => Task.FromResult(Result.FailureCode("SOME_UPSTREAM_FAILED")), Busy, CancellationToken.None))
            .ErrorCode.Should().Be("SOME_UPSTREAM_FAILED", "a success frees the service at once");

        var thrown = () => guard.RunAsync<Result>(serviceId, () => throw new InvalidOperationException("boom"), Busy, CancellationToken.None);
        await thrown.Should().ThrowAsync<InvalidOperationException>();

        (await guard.RunAsync(serviceId, () => Task.FromResult(Result.Success()), Busy, CancellationToken.None))
            .IsSuccess.Should().BeTrue("a call that threw still frees the service");
    }

    /// <summary>A holder that died without giving the lease back holds the service only until the lease expires.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RunAsync_LeaseOfACrashedHolderExpired_RunsTheCallAsync()
    {
        using var scope = factory.Services.CreateScope();
        var lease = scope.ServiceProvider.GetRequiredService<IJobLease>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var guard = scope.ServiceProvider.GetRequiredService<ServiceLifecycleGuard>();
        var serviceId = Random.Shared.Next(1_000_000, int.MaxValue);

        // A holder that took the lease longer ago than the in-flight window and never came back.
        var stale = clock.UtcNow - ServiceLifecycleGuard.InFlight - TimeSpan.FromMinutes(1);
        (await lease.TryAcquireAsync(
            new JobLeaseClaim(ServiceLifecycleGuard.KeyOf(serviceId), "crashed-instance", stale, ServiceLifecycleGuard.InFlight),
            CancellationToken.None)).Acquired.Should().BeTrue();

        (await guard.RunAsync(serviceId, () => Task.FromResult(Result.Success()), Busy, CancellationToken.None))
            .IsSuccess.Should().BeTrue("an expired lease no longer holds the service");
    }

    /// <summary>
    /// A live holder of the lease keeps a lifecycle command of the service from reaching the provider: the command answers the
    /// conflict before it reads the service.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task LifecycleCommands_WhileTheServiceIsHeld_AnswerTheConflictAsync()
    {
        using var scope = factory.Services.CreateScope();
        var lease = scope.ServiceProvider.GetRequiredService<IJobLease>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        var serviceId = Random.Shared.Next(1_000_000, int.MaxValue);
        var key = ServiceLifecycleGuard.KeyOf(serviceId);

        (await lease.TryAcquireAsync(new JobLeaseClaim(key, "other-instance", clock.UtcNow, ServiceLifecycleGuard.InFlight), CancellationToken.None))
            .Acquired.Should().BeTrue();
        try
        {
            (await bus.InvokeAsync<Result>(new ChangePackageCommand(serviceId, "any-package"), CancellationToken.None))
                .ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING);
            (await bus.InvokeAsync<Result>(new ReinstallServiceCommand(serviceId), CancellationToken.None))
                .ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_LIFECYCLE_ALREADY_RUNNING);
        }
        finally
        {
            await lease.CompleteAsync(new JobLeaseRelease(key, "other-instance", clock.UtcNow, false, TimeSpan.Zero), CancellationToken.None);
        }

        // Freed, the same command reaches the service lookup again.
        (await bus.InvokeAsync<Result>(new ChangePackageCommand(serviceId, "any-package"), CancellationToken.None))
            .ErrorCode.Should().Be(HostpanelErrorCodes.SERVICE_NOT_FOUND);
    }

    /// <summary>A caller cancelled before the claim never takes the service, so it is not left held for the whole lease.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RunAsync_CancelledBeforeTheClaim_ThrowsAndLeavesTheServiceFreeAsync()
    {
        using var scope = factory.Services.CreateScope();
        var guard = scope.ServiceProvider.GetRequiredService<ServiceLifecycleGuard>();
        var serviceId = Random.Shared.Next(1_000_000, int.MaxValue);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var ran = false;

        var call = () => guard.RunAsync(
            serviceId,
            () =>
            {
                ran = true;
                return Task.FromResult(Result.Success());
            },
            Busy,
            cancelled.Token);

        await call.Should().ThrowAsync<OperationCanceledException>();
        ran.Should().BeFalse();
        (await guard.RunAsync(serviceId, () => Task.FromResult(Result.Success()), Busy, CancellationToken.None))
            .IsSuccess.Should().BeTrue("a cancelled caller never held the service");
    }

    /// <summary>A release the lease store refuses is logged, not thrown over the call's own outcome.</summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task RunAsync_WhenTheReleaseFails_ReturnsTheCallsOutcomeAsync()
    {
        using var scope = factory.Services.CreateScope();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
        var guard = new ServiceLifecycleGuard(
            new FailingReleaseLease(scope.ServiceProvider.GetRequiredService<IJobLease>()),
            clock,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ServiceLifecycleGuard>.Instance);
        var serviceId = Random.Shared.Next(1_000_000, int.MaxValue);

        var outcome = await guard.RunAsync(serviceId, () => Task.FromResult(Result.Success()), Busy, CancellationToken.None);

        outcome.IsSuccess.Should().BeTrue();
    }

    /// <summary>A lease store whose release always fails; claims go to the real store.</summary>
    /// <param name="inner">The real store.</param>
    private sealed class FailingReleaseLease(IJobLease inner) : IJobLease
    {
        /// <inheritdoc/>
        public Task<JobLeaseDecision> TryAcquireAsync(JobLeaseClaim claim, CancellationToken ct) => inner.TryAcquireAsync(claim, ct);

        /// <inheritdoc/>
        public Task CompleteAsync(JobLeaseRelease release, CancellationToken ct) =>
            throw new InvalidOperationException("The lease store is out of reach.");

        /// <inheritdoc/>
        public Task<DateTimeOffset?> GetLastSucceededAtAsync(string jobName, CancellationToken ct) => inner.GetLastSucceededAtAsync(jobName, ct);
    }
}
