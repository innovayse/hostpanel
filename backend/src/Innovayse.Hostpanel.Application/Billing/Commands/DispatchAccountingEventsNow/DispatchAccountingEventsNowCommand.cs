using Innovayse.Hostpanel.Application.Billing.Commands.DispatchAccountingEventsCron;
using Innovayse.Hostpanel.Shared.Contracts.Interfaces;

namespace Innovayse.Hostpanel.Application.Billing.Commands.DispatchAccountingEventsNow;

/// <summary>
/// One extra pass of the accounting sync dispatch, started right after a billing document change commits so a ledger hears
/// about it in seconds instead of at the next beat. Nothing is scheduled: a separate command from
/// <see cref="DispatchAccountingEventsCronCommand"/> so that kicking the dispatch can never start a second chain. Best
/// effort: the record is already saved, and the scheduled chain delivers it if this pass never runs.
/// </summary>
public sealed record DispatchAccountingEventsNowCommand : IRecurringJob;
