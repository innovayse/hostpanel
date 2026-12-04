using System.ComponentModel.DataAnnotations;
using Innovayse.Hostpanel.Shared.Infrastructure;

namespace Innovayse.Hostpanel.Shared.Settings;

/// <summary>
/// When every recurring job runs, and how the instances of the application share them. The startup
/// services and the job handlers read the same values here, so an hour or an interval is stated
/// once. Bound from the <c>ScheduledJobs</c> section; every value has a safe default.
/// </summary>
public sealed class ScheduledJobsOptions : IValidatableObject
{
    /// <summary>The configuration section these options bind from.</summary>
    public const string SectionName = "ScheduledJobs";

    /// <summary>
    /// UTC hour (0-23) of the daily exchange rate update. Earlier than the other daily jobs, so the jobs of
    /// the day find the rates already refreshed.
    /// </summary>
    [Range(0, 23)]
    public int UpdateExchangeRatesHour { get; init; } = 3;

    /// <summary>UTC hour (0-23) of the daily sync of domain TLD cost prices.</summary>
    [Range(0, 23)]
    public int SyncTldCostPricesHour { get; init; } = 4;

    /// <summary>UTC hour (0-23) of the daily renewal run.</summary>
    [Range(0, 23)]
    public int ProcessRenewalsHour { get; init; } = 5;

    /// <summary>UTC hour (0-23) of the daily billable items run.</summary>
    [Range(0, 23)]
    public int ProcessBillableItemsHour { get; init; } = 6;

    /// <summary>UTC hour (0-23) of the daily renewal reminders.</summary>
    [Range(0, 23)]
    public int SendRenewalRemindersHour { get; init; } = 6;

    /// <summary>UTC hour (0-23) of the daily free trial run: reminders, conversions and terminations.</summary>
    [Range(0, 23)]
    public int ProcessTrialsHour { get; init; } = 6;

    /// <summary>UTC hour (0-23) of the daily server account count sync.</summary>
    [Range(0, 23)]
    public int SyncServerAccountCountsHour { get; init; } = 6;

    /// <summary>UTC hour (0-23) of the daily overdue invoice check.</summary>
    [Range(0, 23)]
    public int CheckOverdueInvoicesHour { get; init; } = 7;

    /// <summary>UTC hour (0-23) of the daily auto-termination of long-suspended services.</summary>
    [Range(0, 23)]
    public int AutoTerminateSuspendedHour { get; init; } = 8;

    /// <summary>UTC hour (0-23) of the daily suspension of services with overdue invoices.</summary>
    [Range(0, 23)]
    public int SuspendOverdueServicesHour { get; init; } = 9;

    /// <summary>UTC hour (0-23) of the daily domain expiry check.</summary>
    [Range(0, 23)]
    public int CheckDomainExpiriesHour { get; init; } = 9;

    /// <summary>UTC hour (0-23) of the daily GitHub release update check.</summary>
    [Range(0, 23)]
    public int CheckReleaseUpdatesHour { get; init; } = 10;

    /// <summary>UTC hour (0-23) of the daily re-check of clients' VAT numbers.</summary>
    [Range(0, 23)]
    public int RecheckVatNumbersHour { get; init; } = 2;

    /// <summary>
    /// Days a client's VAT number check stays current before the daily re-check asks the VAT number service again, so a
    /// number that stops being valid stops the reverse charge for new invoices within this many days.
    /// </summary>
    [Range(1, 365)]
    public int VatRecheckAfterDays { get; init; } = 7;

    /// <summary>
    /// Days a valid VAT number check keeps the reverse charge on new invoices. A check older than this no longer counts, so the
    /// invoice is taxed again until the number is checked once more: the reverse charge fails closed when the daily re-check
    /// stops running (switched off, a register that never answers) instead of holding on to a verdict nobody renewed. Longer
    /// than <see cref="VatRecheckAfterDays"/>, so a healthy re-check always renews a check before it lapses.
    /// </summary>
    [Range(2, 730)]
    public int VatCheckValidForDays { get; init; } = 30;

    /// <summary>How many clients one daily re-check pass checks at most; the clients left over are first in line the next day.</summary>
    [Range(1, 5000)]
    public int VatRecheckBatchSize { get; init; } = 500;

    /// <summary>
    /// How many answers in a row may come back without a verdict for one country before a re-check pass stops asking about that
    /// country. Its register is then down, and asking for every remaining client of it would only wait out a timeout each; the
    /// other countries are still checked, and the next daily run starts again.
    /// </summary>
    [Range(1, 1000)]
    public int VatRecheckStopAfterUnavailable { get; init; } = 5;

    /// <summary>
    /// When <see langword="true"/>, the daily re-check of VAT numbers is skipped entirely and no outbound request is made
    /// to the VAT number services. Set this for installations that have no outbound internet access; a number is then
    /// checked only when staff run the check or the client changes it.
    /// </summary>
    public bool DisableVatRechecks { get; init; }

    /// <summary>
    /// When <see langword="true"/>, the daily release-update check is skipped entirely and no
    /// outbound request is made to GitHub. Set this for installations that have no outbound
    /// internet access.
    /// </summary>
    public bool DisableReleaseUpdateChecks { get; init; }

    /// <summary>
    /// When <see langword="true"/>, the daily exchange rate update is skipped entirely and no outbound
    /// request is made to the rate source. Set this for installations that have no outbound internet
    /// access; the rates then change only by hand or from the admin panel's update button.
    /// </summary>
    public bool DisableExchangeRateUpdates { get; init; }

    /// <summary>Minutes between the end of one gateway payment reconciliation and the start of the next.</summary>
    [Range(1, 1440)]
    public int ReconcileGatewayPaymentsIntervalMinutes { get; init; } = 5;

    /// <summary>
    /// Minutes between the end of one pass over the gateway refunds that are waiting for their payout and the start of
    /// the next. A plugin's read request settles a refund sooner; the pass is the safety net.
    /// </summary>
    [Range(1, 1440)]
    public int SettlePendingGatewayRefundsIntervalMinutes { get; init; } = 15;

    /// <summary>
    /// Hours after which a gateway refund still waiting for its payout counts as overdue: staff are told once, and the pass
    /// keeps asking the gateway about it.
    /// </summary>
    [Range(1, 2160)]
    public int PendingRefundAlertAfterHours { get; init; } = 72;

    /// <summary>
    /// Minutes a gateway payment session must have been running before the reconciler first asks the
    /// gateway about it. Hosted sessions last 20 minutes, so anything younger may still be on the
    /// payment page; the default leaves a margin past that.
    /// </summary>
    [Range(1, 1440)]
    public int GatewaySessionSettleMinutes { get; init; } = 25;

    /// <summary>
    /// Minutes the reconciler waits after its first ask about a still pending session before it asks
    /// again; every later wait doubles, up to <see cref="GatewayCheckMaxIntervalMinutes"/>.
    /// </summary>
    [Range(1, 1440)]
    public int GatewayCheckBackoffStartMinutes { get; init; } = 5;

    /// <summary>
    /// Upper bound, in minutes, of the wait between two asks about the same pending session, so a
    /// payment that stays pending is still looked at a few times a day.
    /// </summary>
    [Range(1, 1440)]
    public int GatewayCheckMaxIntervalMinutes { get; init; } = 360;

    /// <summary>
    /// Hours after which a gateway session still pending counts as stalled: staff are told once, and
    /// a settled invoice's leftover session is no longer swept for late money.
    /// </summary>
    [Range(1, 720)]
    public int GatewayStalledAfterHours { get; init; } = 24;

    /// <summary>Minutes between the end of one retry of the pending licences and the start of the next.</summary>
    [Range(1, 1440)]
    public int RetryPendingLicencesIntervalMinutes { get; init; } = 10;

    /// <summary>Minutes between the end of one pending domain status sync and the start of the next.</summary>
    [Range(1, 1440)]
    public int SyncPendingDomainStatusesIntervalMinutes { get; init; } = 15;

    /// <summary>Minutes between the end of one check of the monitored status page components and the start of the next.</summary>
    [Range(1, 60)]
    public int CheckStatusComponentsIntervalMinutes { get; init; } = 5;

    /// <summary>Minutes between the end of one pass over the certificate orders the authorities still work on and the start of the next.</summary>
    [Range(1, 1440)]
    public int PollCertificateOrdersIntervalMinutes { get; init; } = 5;

    /// <summary>
    /// Days a status page check record is kept before the check job deletes it. At least 90, the widest window
    /// the uptime figures are reported over, and a little more by default so the oldest day of that window is whole.
    /// </summary>
    [Range(90, 3650)]
    public int StatusCheckRetentionDays { get; init; } = 100;

    /// <summary>Seconds between the end of one fulfilment dispatch pass and the start of the next.</summary>
    [Range(1, 3600)]
    public int DispatchFulfilmentIntervalSeconds { get; init; } = 30;

    /// <summary>Seconds between the end of one notification channel dispatch pass and the start of the next.</summary>
    [Range(1, 3600)]
    public int DispatchNotificationsIntervalSeconds { get; init; } = 30;

    /// <summary>
    /// Seconds between the end of one email campaign dispatch pass and the start of the next. A pass starts the campaigns whose
    /// send time has come and sends one batch of mails of every campaign that is sending, so this is also how soon a campaign
    /// sent "now" begins and how fast a large one goes out.
    /// </summary>
    [Range(1, 3600)]
    public int DispatchEmailCampaignsIntervalSeconds { get; init; } = 30;

    /// <summary>
    /// How many fulfilment deliveries one dispatch pass makes at most. A pass stops there and the next
    /// one carries on, so a backlog never keeps one pass (and the job it holds) running without end.
    /// </summary>
    [Range(1, 500)]
    public int FulfilmentBatchSize { get; init; } = 50;

    /// <summary>
    /// Seconds a fulfilment plugin has to answer one delivery before the attempt counts as failed, so a
    /// plugin that never answers cannot hold the dispatch pass. The claim on the record lasts twice as long.
    /// </summary>
    [Range(1, 600)]
    public int FulfilmentCallTimeoutSeconds { get; init; } = 60;

    /// <summary>Seconds between the end of one accounting sync dispatch pass and the start of the next.</summary>
    [Range(1, 3600)]
    public int DispatchAccountingEventsIntervalSeconds { get; init; } = 30;

    /// <summary>
    /// How many accounting event deliveries one dispatch pass makes at most. A pass stops there and the next one carries
    /// on, so a backlog never keeps one pass (and the job it holds) running without end.
    /// </summary>
    [Range(1, 500)]
    public int AccountingSyncBatchSize { get; init; } = 50;

    /// <summary>
    /// Seconds an accounting sync plugin has to answer one delivery before the attempt counts as failed. The claim on the
    /// record lasts twice as long.
    /// </summary>
    [Range(1, 600)]
    public int AccountingSyncCallTimeoutSeconds { get; init; } = 60;

    /// <summary>
    /// Minutes a pass may hold its job before another instance may take it over. Longer than the
    /// longest pass, or a slow pass is started a second time while it is still running.
    /// </summary>
    [Range(1, 1440)]
    public int LeaseMinutes { get; init; } = 60;

    /// <summary>
    /// Seconds a job stays closed to other instances after a pass succeeded, so an instance whose
    /// timer fires just after the pass finished does not repeat it. 0 turns the rest off.
    /// </summary>
    [Range(0, 3600)]
    public int RestSeconds { get; init; } = 60;

    /// <summary>Minutes between the end of one recovery of stalled migration pulls and the start of the next.</summary>
    [Range(1, 1440)]
    public int RecoverInterruptedMigrationJobsIntervalMinutes { get; init; } = 5;

    /// <summary>
    /// Seconds between the end of one pass of the plugin registry enrolment and the start of the next. A pass that has nothing
    /// to do (the identity is verified, the registry is off, a back-off still runs) makes no call, so this only bounds how soon a
    /// due retry is noticed; how often the registry is asked is the back-off kept on the identity.
    /// </summary>
    [Range(10, 3600)]
    public int EnrollRegistryInstanceIntervalSeconds { get; init; } = 60;

    /// <summary>
    /// Minutes between the end of one sweep of expired plugin store values and the start of the next. An expired value is
    /// already invisible to the plugin and ignored by its key count, so the sweep only frees the rows.
    /// </summary>
    [Range(1, 1440)]
    public int SweepExpiredPluginDataIntervalMinutes { get; init; } = 15;

    /// <summary>
    /// Seconds between the heartbeats a running migration pull writes. A pull saves its progress after
    /// every record, so this only bounds how often that save also refreshes the heartbeat.
    /// </summary>
    [Range(1, 600)]
    public int MigrationHeartbeatSeconds { get; init; } = 30;

    /// <summary>
    /// Minutes without a heartbeat after which a queued or running migration job counts as abandoned
    /// and is failed so it can be retried. Longer than the slowest page the source may take to answer.
    /// </summary>
    [Range(1, 1440)]
    public int MigrationStaleAfterMinutes { get; init; } = 15;

    /// <summary>How many times scheduling a job's next run is attempted before it is given up and logged.</summary>
    [Range(1, 10)]
    public int ScheduleAttempts { get; init; } = 5;

    /// <summary>Seconds waited between two attempts to schedule a job's next run.</summary>
    [Range(0, 600)]
    public int ScheduleRetryDelaySeconds { get; init; } = 5;

    /// <summary>Gets the schedule of the exchange rate update.</summary>
    public JobSchedule UpdateExchangeRates => JobSchedule.Daily(UpdateExchangeRatesHour);

    /// <summary>Gets the schedule of the TLD cost price sync.</summary>
    public JobSchedule SyncTldCostPrices => JobSchedule.Daily(SyncTldCostPricesHour);

    /// <summary>Gets the schedule of the renewal run.</summary>
    public JobSchedule ProcessRenewals => JobSchedule.Daily(ProcessRenewalsHour);

    /// <summary>Gets the schedule of the billable items run.</summary>
    public JobSchedule ProcessBillableItems => JobSchedule.Daily(ProcessBillableItemsHour);

    /// <summary>Gets the schedule of the renewal reminders.</summary>
    public JobSchedule SendRenewalReminders => JobSchedule.Daily(SendRenewalRemindersHour);

    /// <summary>Gets the schedule of the free trial run.</summary>
    public JobSchedule ProcessTrials => JobSchedule.Daily(ProcessTrialsHour);

    /// <summary>Gets the schedule of the server account count sync.</summary>
    public JobSchedule SyncServerAccountCounts => JobSchedule.Daily(SyncServerAccountCountsHour);

    /// <summary>Gets the schedule of the overdue invoice check.</summary>
    public JobSchedule CheckOverdueInvoices => JobSchedule.Daily(CheckOverdueInvoicesHour);

    /// <summary>Gets the schedule of the auto-termination of long-suspended services.</summary>
    public JobSchedule AutoTerminateSuspended => JobSchedule.Daily(AutoTerminateSuspendedHour);

    /// <summary>Gets the schedule of the suspension of services with overdue invoices.</summary>
    public JobSchedule SuspendOverdueServices => JobSchedule.Daily(SuspendOverdueServicesHour);

    /// <summary>Gets the schedule of the domain expiry check.</summary>
    public JobSchedule CheckDomainExpiries => JobSchedule.Daily(CheckDomainExpiriesHour);

    /// <summary>Gets the schedule of the GitHub release update check.</summary>
    public JobSchedule CheckReleaseUpdates => JobSchedule.Daily(CheckReleaseUpdatesHour);

    /// <summary>Gets the schedule of the re-check of VAT numbers.</summary>
    public JobSchedule RecheckVatNumbers => JobSchedule.Daily(RecheckVatNumbersHour);

    /// <summary>Gets how old a VAT number check must be before the re-check asks again, as a span.</summary>
    public TimeSpan VatRecheckAfter => TimeSpan.FromDays(VatRecheckAfterDays);

    /// <summary>Gets how long a valid VAT number check keeps the reverse charge, as a span.</summary>
    public TimeSpan VatCheckValidFor => TimeSpan.FromDays(VatCheckValidForDays);

    /// <summary>Gets the schedule of the gateway payment reconciliation.</summary>
    public JobSchedule ReconcileGatewayPayments =>
        JobSchedule.Every(TimeSpan.FromMinutes(ReconcileGatewayPaymentsIntervalMinutes));

    /// <summary>Gets the schedule of the pass over the gateway refunds that are waiting for their payout.</summary>
    public JobSchedule SettlePendingGatewayRefunds =>
        JobSchedule.Every(TimeSpan.FromMinutes(SettlePendingGatewayRefundsIntervalMinutes));

    /// <summary>Gets the schedule of the retry of the licences that are still pending at the vendor.</summary>
    public JobSchedule RetryPendingLicences =>
        JobSchedule.Every(TimeSpan.FromMinutes(RetryPendingLicencesIntervalMinutes));

    /// <summary>Gets the schedule of the pending domain status sync.</summary>
    public JobSchedule SyncPendingDomainStatuses =>
        JobSchedule.Every(TimeSpan.FromMinutes(SyncPendingDomainStatusesIntervalMinutes));

    /// <summary>Gets the schedule of the status page component checks.</summary>
    public JobSchedule CheckStatusComponents =>
        JobSchedule.Every(TimeSpan.FromMinutes(CheckStatusComponentsIntervalMinutes));

    /// <summary>Gets the schedule of the pass over the certificate orders the authorities still work on.</summary>
    public JobSchedule PollCertificateOrders =>
        JobSchedule.Every(TimeSpan.FromMinutes(PollCertificateOrdersIntervalMinutes));

    /// <summary>Gets how long a status page check record is kept, as a span.</summary>
    public TimeSpan StatusCheckRetention => TimeSpan.FromDays(StatusCheckRetentionDays);

    /// <summary>Gets the schedule of the fulfilment dispatch.</summary>
    public JobSchedule DispatchFulfilment =>
        JobSchedule.Every(TimeSpan.FromSeconds(DispatchFulfilmentIntervalSeconds));

    /// <summary>Gets the schedule of the notification channel dispatch.</summary>
    public JobSchedule DispatchNotifications =>
        JobSchedule.Every(TimeSpan.FromSeconds(DispatchNotificationsIntervalSeconds));

    /// <summary>Gets the schedule of the email campaign dispatch.</summary>
    public JobSchedule DispatchEmailCampaigns =>
        JobSchedule.Every(TimeSpan.FromSeconds(DispatchEmailCampaignsIntervalSeconds));

    /// <summary>Gets how long a fulfilment plugin has to answer one delivery, as a span.</summary>
    public TimeSpan FulfilmentCallTimeout => TimeSpan.FromSeconds(FulfilmentCallTimeoutSeconds);

    /// <summary>
    /// Gets how long a dispatcher's claim on a fulfilment record lasts: twice the time the plugin has to
    /// answer, so the claim outlives the call and the save of its outcome. A dispatcher that dies in
    /// between is noticed once the claim has run out.
    /// </summary>
    public TimeSpan FulfilmentLease => FulfilmentCallTimeout * 2;

    /// <summary>Gets the schedule of the accounting sync dispatch.</summary>
    public JobSchedule DispatchAccountingEvents =>
        JobSchedule.Every(TimeSpan.FromSeconds(DispatchAccountingEventsIntervalSeconds));

    /// <summary>Gets how long an accounting sync plugin has to answer one delivery, as a span.</summary>
    public TimeSpan AccountingSyncCallTimeout => TimeSpan.FromSeconds(AccountingSyncCallTimeoutSeconds);

    /// <summary>
    /// Gets how long a dispatcher's claim on an accounting event record lasts: twice the time the plugin has to answer, so
    /// the claim outlives the call and the save of its outcome.
    /// </summary>
    public TimeSpan AccountingSyncLease => AccountingSyncCallTimeout * 2;

    /// <summary>Gets how long a pass holds its job, as a span.</summary>
    public TimeSpan Lease => TimeSpan.FromMinutes(LeaseMinutes);

    /// <summary>Gets how long a successful pass keeps its job closed to other instances, as a span.</summary>
    public TimeSpan Rest => TimeSpan.FromSeconds(RestSeconds);

    /// <summary>Gets the wait between two attempts to schedule a next run, as a span.</summary>
    public TimeSpan ScheduleRetryDelay => TimeSpan.FromSeconds(ScheduleRetryDelaySeconds);

    /// <summary>Gets the schedule of the recovery of stalled migration pulls.</summary>
    public JobSchedule RecoverInterruptedMigrationJobs =>
        JobSchedule.Every(TimeSpan.FromMinutes(RecoverInterruptedMigrationJobsIntervalMinutes));

    /// <summary>Gets the schedule of the plugin registry enrolment.</summary>
    public JobSchedule EnrollRegistryInstance =>
        JobSchedule.Every(TimeSpan.FromSeconds(EnrollRegistryInstanceIntervalSeconds));

    /// <summary>Gets the schedule of the sweep of expired plugin store values.</summary>
    public JobSchedule SweepExpiredPluginData =>
        JobSchedule.Every(TimeSpan.FromMinutes(SweepExpiredPluginDataIntervalMinutes));

    /// <summary>Gets the time between the heartbeats of a running migration pull, as a span.</summary>
    public TimeSpan MigrationHeartbeat => TimeSpan.FromSeconds(MigrationHeartbeatSeconds);

    /// <summary>Gets how long a migration job may go without a heartbeat before it counts as abandoned, as a span.</summary>
    public TimeSpan MigrationStaleAfter => TimeSpan.FromMinutes(MigrationStaleAfterMinutes);

    /// <summary>Gets how old a gateway session must be before the reconciler first asks about it, as a span.</summary>
    public TimeSpan GatewaySessionSettle => TimeSpan.FromMinutes(GatewaySessionSettleMinutes);

    /// <summary>Gets how old a pending gateway refund must be for staff to be told about it, as a span.</summary>
    public TimeSpan PendingRefundAlertAfter => TimeSpan.FromHours(PendingRefundAlertAfterHours);

    /// <summary>Gets how old a pending gateway session must be to count as stalled, as a span.</summary>
    public TimeSpan GatewayStalledAfter => TimeSpan.FromHours(GatewayStalledAfterHours);

    /// <summary>
    /// Gets how long the reconciler waits before asking again about a session it has already asked
    /// about <paramref name="checks"/> times: the back-off start, doubled for every ask after the
    /// first, never longer than <see cref="GatewayCheckMaxIntervalMinutes"/>.
    /// </summary>
    /// <param name="checks">How many times the session has been asked about; at least one.</param>
    /// <returns>The wait before the next ask.</returns>
    public TimeSpan GatewayCheckInterval(int checks)
    {
        var minutes = (double)GatewayCheckBackoffStartMinutes;
        for (var ask = 1; ask < checks && minutes < GatewayCheckMaxIntervalMinutes; ask++)
        {
            minutes *= 2;
        }

        return TimeSpan.FromMinutes(Math.Min(minutes, GatewayCheckMaxIntervalMinutes));
    }

    /// <summary>Checks the relations between values that no single range can express.</summary>
    /// <param name="validationContext">The validation context; not used.</param>
    /// <returns>One failure per relation that does not hold, none otherwise.</returns>
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // A check that lapses before the re-check looks at it again would drop the reverse charge of a healthy installation.
        if (VatCheckValidForDays <= VatRecheckAfterDays)
        {
            yield return new ValidationResult(
                "VatCheckValidForDays must be longer than VatRecheckAfterDays.",
                [nameof(VatCheckValidForDays), nameof(VatRecheckAfterDays)]);
        }

        // A cap below the start would make the first wait longer than the cap allows.
        if (GatewayCheckMaxIntervalMinutes < GatewayCheckBackoffStartMinutes)
        {
            yield return new ValidationResult(
                "GatewayCheckMaxIntervalMinutes must not be shorter than GatewayCheckBackoffStartMinutes.",
                [nameof(GatewayCheckMaxIntervalMinutes), nameof(GatewayCheckBackoffStartMinutes)]);
        }

        // A dispatch pass that made every delivery and waited out every timeout must still end before its
        // job lease does, or another instance would start a second pass over the same records.
        if (FulfilmentCallTimeout * FulfilmentBatchSize >= Lease)
        {
            yield return new ValidationResult(
                "FulfilmentBatchSize times FulfilmentCallTimeoutSeconds must be shorter than LeaseMinutes.",
                [nameof(FulfilmentBatchSize), nameof(FulfilmentCallTimeoutSeconds), nameof(LeaseMinutes)]);
        }

        // The same bound for the accounting sync pass.
        if (AccountingSyncCallTimeout * AccountingSyncBatchSize >= Lease)
        {
            yield return new ValidationResult(
                "AccountingSyncBatchSize times AccountingSyncCallTimeoutSeconds must be shorter than LeaseMinutes.",
                [nameof(AccountingSyncBatchSize), nameof(AccountingSyncCallTimeoutSeconds), nameof(LeaseMinutes)]);
        }

        // A job is abandoned only after it missed several beats; a threshold at or under two beats
        // would fail a healthy pull whose save was merely slow.
        if (MigrationStaleAfter <= MigrationHeartbeat * 2)
        {
            yield return new ValidationResult(
                "MigrationStaleAfterMinutes must be longer than two MigrationHeartbeatSeconds.",
                [nameof(MigrationStaleAfterMinutes), nameof(MigrationHeartbeatSeconds)]);
        }
    }
}
