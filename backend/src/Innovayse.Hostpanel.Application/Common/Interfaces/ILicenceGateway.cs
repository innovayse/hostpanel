using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain.Provisioning;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Port to one licence vendor reseller account: issues, reads, moves, suspends, unsuspends and cancels the licences of services. The
/// implementation hides which plugin serves the account. Nothing a method returns or throws carries the licence key or the account's
/// credentials.
/// </summary>
public interface ILicenceGateway
{
    /// <summary>Issues the licence of a service, or finds the one an earlier attempt issued.</summary>
    /// <param name="req">The service, the vendor product, the address and the stable reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// Created or AlreadyExists with the vendor's reference when the licence is active, Pending when the vendor is still issuing it, or
    /// Refused when the vendor answered a state the host cannot activate.
    /// </returns>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">Thrown with the vendor's refusal code, or <c>PROVISIONING_OUTCOME_UNKNOWN</c> when the vendor could not be asked.</exception>
    public Task<ProvisioningResult> IssueAsync(LicenceIssueOrder req, CancellationToken ct);

    /// <summary>Reads one licence from the vendor.</summary>
    /// <param name="req">The service and the vendor's reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence without its key.</returns>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">Thrown with a panel code when the vendor refuses or has no such licence.</exception>
    public Task<LicenceInfo> GetAsync(LicenceOrder req, CancellationToken ct);

    /// <summary>Moves a licence to another IP address or host name.</summary>
    /// <param name="req">The service, the licence and the new address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The licence as it is bound now, with the reference to store.</returns>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">Thrown with a panel code (<c>PANEL_ADDRESS_INVALID</c>, <c>PANEL_ADDRESS_TAKEN</c> among them) when the vendor refuses.</exception>
    public Task<LicenceInfo> RebindAsync(LicenceRebindOrder req, CancellationToken ct);

    /// <summary>
    /// Suspends a licence; one already suspended counts as done. A vendor that cannot suspend returns normally: the host suspends the
    /// service on its own side only and the licence is cancelled at termination.
    /// </summary>
    /// <param name="req">The service, the reference and the reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is suspended.</returns>
    public Task SuspendAsync(SuspendAccountOrder req, CancellationToken ct);

    /// <summary>Re-activates a licence; one already active counts as done. A vendor that cannot unsuspend returns normally.</summary>
    /// <param name="req">The service and the reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is active again.</returns>
    public Task UnsuspendAsync(UnsuspendAccountOrder req, CancellationToken ct);

    /// <summary>Cancels a licence; one already cancelled or unknown to the vendor counts as done.</summary>
    /// <param name="req">The service, the reference and the reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is cancelled.</returns>
    public Task CancelAsync(TerminateAccountOrder req, CancellationToken ct);

    /// <summary>Lists the products the reseller account may sell.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The vendor's products, each once.</returns>
    public Task<IReadOnlyList<LicenceProductDto>> ListProductsAsync(CancellationToken ct);
}
