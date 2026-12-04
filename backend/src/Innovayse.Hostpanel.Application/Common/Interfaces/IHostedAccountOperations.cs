using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Application.Provisioning.Common.Enums;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Suspends, unsuspends and terminates the hosting account behind a client service on the
/// panel of the server it lives on.
/// </summary>
/// <remarks>
/// One place for the server lookup, the provider call and the logging of a failure, which the
/// staff commands and the domain-event handlers all need. A command maps
/// <see cref="HostedAccountOutcome.Failed"/> to its own error code; an event handler only has the
/// log line this writes. <see cref="HostedAccountOutcome.Busy"/> is not a failure: nothing was sent, so a command answers
/// <c>SERVICE_LIFECYCLE_ALREADY_RUNNING</c> and an event handler throws for its delivery to be retried.
/// </remarks>
public interface IHostedAccountOperations
{
    /// <summary>Suspends the hosting account on its panel.</summary>
    /// <param name="input">The account to suspend and why.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel was told, had nothing to tell, or refused.</returns>
    public Task<HostedAccountOutcome> SuspendAsync(HostedAccountSuspension input, CancellationToken ct);

    /// <summary>Reactivates a suspended hosting account on its panel.</summary>
    /// <param name="input">The account to reactivate.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel was told, had nothing to tell, or refused.</returns>
    public Task<HostedAccountOutcome> UnsuspendAsync(HostedAccountUnsuspension input, CancellationToken ct);

    /// <summary>
    /// Removes the hosting account from its panel, or terminates the virtual server on its platform, which may remove it later.
    /// </summary>
    /// <param name="input">The account to remove and why.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Whether the panel was told, had nothing to tell, or refused, and the date the platform removes a virtual server it keeps until then.
    /// </returns>
    public Task<HostedAccountTerminationResult> TerminateAsync(HostedAccountTermination input, CancellationToken ct);
}
