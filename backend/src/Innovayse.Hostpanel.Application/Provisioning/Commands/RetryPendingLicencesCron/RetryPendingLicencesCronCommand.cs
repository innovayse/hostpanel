using Innovayse.Hostpanel.Shared.Contracts.Interfaces;

namespace Innovayse.Hostpanel.Application.Provisioning.Commands.RetryPendingLicencesCron;

/// <summary>
/// Recurring job that asks the licence vendor again for every licence service that is still Pending: one whose vendor could not be
/// reached or was still issuing when the order was fulfilled.
/// </summary>
public sealed record RetryPendingLicencesCronCommand : IRecurringJob;
