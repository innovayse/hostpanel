using Innovayse.Hostpanel.Shared.Contracts.Interfaces;

namespace Innovayse.Hostpanel.Application.Notifications.Channels.Commands.DispatchNotificationsCron;

/// <summary>
/// Recurring job that delivers the due notification channel messages. Self-reschedules at the interval set in
/// <c>ScheduledJobsOptions</c>, from the end of each pass.
/// </summary>
public sealed record DispatchNotificationsCronCommand : IRecurringJob;
