using System.ComponentModel.DataAnnotations;
using Innovayse.Hostpanel.Application.Notifications.Channels;
using Innovayse.Hostpanel.Shared.Settings;

namespace Innovayse.Hostpanel.Integration.Tests.Shared;

/// <summary>
/// <see cref="ScheduledJobsOptions"/> validation of the migration heartbeat: a job is abandoned only
/// after it missed several beats, never at the heartbeat interval itself.
/// </summary>
public sealed class ScheduledJobsOptionsTests
{
    /// <summary>The defaults leave room for many heartbeats before a job counts as abandoned.</summary>
    [Fact]
    public void Defaults_AreValid()
    {
        Validate(new ScheduledJobsOptions()).Should().BeEmpty();
    }

    /// <summary>A stale threshold at or under two heartbeats is refused, so a slow save never fails a healthy pull.</summary>
    /// <param name="heartbeatSeconds">The heartbeat interval.</param>
    /// <param name="staleMinutes">The stale threshold.</param>
    [Theory]
    [InlineData(60, 2)]
    [InlineData(60, 1)]
    [InlineData(300, 5)]
    public void StaleThresholdWithinTwoHeartbeats_IsRefused(int heartbeatSeconds, int staleMinutes)
    {
        var options = new ScheduledJobsOptions { MigrationHeartbeatSeconds = heartbeatSeconds, MigrationStaleAfterMinutes = staleMinutes };

        Validate(options).Should().ContainSingle();
    }

    /// <summary>The wait between two asks about one pending gateway session doubles with every ask and stops at the upper bound.</summary>
    /// <param name="checks">How many times the session was already asked about.</param>
    /// <param name="expectedMinutes">The wait before the next ask.</param>
    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    [InlineData(3, 20)]
    [InlineData(7, 320)]
    [InlineData(8, 360)]
    [InlineData(50, 360)]
    public void GatewayCheckInterval_DoublesUpToTheUpperBound(int checks, int expectedMinutes)
    {
        new ScheduledJobsOptions().GatewayCheckInterval(checks).Should().Be(TimeSpan.FromMinutes(expectedMinutes));
    }

    /// <summary>An upper bound shorter than the back-off start is refused.</summary>
    [Fact]
    public void GatewayCheckMaxBelowItsStart_IsRefused()
    {
        var options = new ScheduledJobsOptions { GatewayCheckBackoffStartMinutes = 30, GatewayCheckMaxIntervalMinutes = 10 };

        Validate(options).Should().ContainSingle();
    }

    /// <summary>The fulfilment dispatch runs every 30 seconds, its claim lasts twice the call timeout, and the defaults fit the job lease.</summary>
    [Fact]
    public void FulfilmentDispatch_DefaultsAreThirtySecondsWithATwiceTimeoutLease()
    {
        var options = new ScheduledJobsOptions();

        options.DispatchFulfilmentIntervalSeconds.Should().Be(30);
        options.FulfilmentLease.Should().Be(options.FulfilmentCallTimeout * 2);
        (options.FulfilmentCallTimeout * options.FulfilmentBatchSize).Should().BeLessThan(options.Lease);
    }

    /// <summary>The accounting sync dispatch runs every 30 seconds, its claim lasts twice the call timeout, and the defaults fit the job lease.</summary>
    [Fact]
    public void AccountingDispatch_DefaultsAreThirtySecondsWithATwiceTimeoutLease()
    {
        var options = new ScheduledJobsOptions();

        options.DispatchAccountingEventsIntervalSeconds.Should().Be(30);
        options.AccountingSyncLease.Should().Be(options.AccountingSyncCallTimeout * 2);
        (options.AccountingSyncCallTimeout * options.AccountingSyncBatchSize).Should().BeLessThan(options.Lease);
        Validate(options).Should().BeEmpty();
    }

    /// <summary>An accounting batch that could outlast the job lease is refused, so two instances never run a pass over the same records.</summary>
    [Fact]
    public void AccountingBatchThatCouldOutlastTheJobLease_IsRefused()
    {
        var options = new ScheduledJobsOptions { AccountingSyncBatchSize = 100, AccountingSyncCallTimeoutSeconds = 60, LeaseMinutes = 60 };

        Validate(options).Should().ContainSingle()
            .Which.MemberNames.Should().Contain(nameof(ScheduledJobsOptions.AccountingSyncBatchSize));
    }

    /// <summary>
    /// The notification dispatch runs every 30 seconds, and a full pass of channel calls that all run to their timeout ends
    /// well inside the job lease, so a second instance never starts a pass over the same rows; the claim on a row outlasts
    /// the call, so a live call is never taken over.
    /// </summary>
    [Fact]
    public void NotificationDispatch_DefaultsFitTheJobLease()
    {
        var options = new ScheduledJobsOptions();

        options.DispatchNotificationsIntervalSeconds.Should().Be(30);
        (NotificationDispatcher.CallTimeout * NotificationDispatcher.BatchSize).Should().BeLessThan(options.Lease);
        NotificationDispatcher.Lease.Should().BeGreaterThan(NotificationDispatcher.CallTimeout);
    }

    /// <summary>A batch that could outlast the job lease is refused, or another instance would start a second pass over the same records.</summary>
    [Fact]
    public void FulfilmentBatchThatCouldOutlastTheJobLease_IsRefused()
    {
        var options = new ScheduledJobsOptions { FulfilmentBatchSize = 100, FulfilmentCallTimeoutSeconds = 60, LeaseMinutes = 60 };

        Validate(options).Should().ContainSingle();
    }

    /// <summary>A <c>CheckReleaseUpdatesHour</c> outside 0-23 is refused.</summary>
    /// <param name="hour">An out-of-range hour value.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    [InlineData(100)]
    public void CheckReleaseUpdatesHour_OutOfRange_IsRefused(int hour)
    {
        var options = new ScheduledJobsOptions { CheckReleaseUpdatesHour = hour };

        Validate(options).Should().ContainSingle();
    }

    /// <summary>Every hour on the clock face (0-23) is a valid setting.</summary>
    /// <param name="hour">A valid hour value.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(23)]
    public void CheckReleaseUpdatesHour_ValidHour_Passes(int hour)
    {
        var options = new ScheduledJobsOptions { CheckReleaseUpdatesHour = hour };

        Validate(options).Should().BeEmpty();
    }

    /// <summary>A VAT number check that lapses no later than the re-check asks again would drop the reverse charge of a healthy installation, so it is refused.</summary>
    /// <param name="validForDays">How long a valid check keeps the reverse charge.</param>
    /// <param name="recheckAfterDays">The age that makes a check due again.</param>
    /// <param name="valid">Whether the pair is accepted.</param>
    [Theory]
    [InlineData(30, 7, true)]
    [InlineData(8, 7, true)]
    [InlineData(7, 7, false)]
    [InlineData(3, 7, false)]
    public void VatCheckValidForDays_MustOutlastTheRecheckAge(int validForDays, int recheckAfterDays, bool valid)
    {
        var options = new ScheduledJobsOptions { VatCheckValidForDays = validForDays, VatRecheckAfterDays = recheckAfterDays };

        Validate(options).Should().HaveCount(valid ? 0 : 1);
    }

    /// <summary>Runs the full options validation, annotations and relations alike.</summary>
    /// <param name="options">The options to check.</param>
    /// <returns>The failures found.</returns>
    private static List<ValidationResult> Validate(ScheduledJobsOptions options)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }
}
