using Innovayse.Hostpanel.Shared.Contracts.Interfaces;

namespace Innovayse.Hostpanel.Application.Billing.Commands.SettlePendingGatewayRefundsCron;

/// <summary>
/// Recurring job that asks the payment plugins about the gateway refunds they accepted but had not paid out, and records
/// each one once it is paid out or releases it once it failed. Scheduled on startup by <c>BillingScheduledJobsStartup</c>
/// and by its own handler after every pass.
/// </summary>
public sealed record SettlePendingGatewayRefundsCronCommand : IRecurringJob;
