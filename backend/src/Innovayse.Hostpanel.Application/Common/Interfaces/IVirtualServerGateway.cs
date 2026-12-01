using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Abstraction over a virtual server platform: the operations the host runs on the virtual servers it provisioned for its clients.
/// A separate port from <see cref="IProvisioningProvider"/>, which describes a hosting account on a control panel (a domain, a user
/// name, a login); a virtual server is created from a plan and an image and is named after its host name. Implementations live in
/// the Infrastructure layer and are built per server by <see cref="IVirtualServerGatewayFactory"/>.
/// </summary>
public interface IVirtualServerGateway
{
    /// <summary>
    /// Creates a virtual server on the platform. Idempotent on <see cref="VirtualServerProvisionOrder.Name"/>: a server the platform
    /// already holds under that name is the earlier attempt and is answered, not created again.
    /// </summary>
    /// <param name="req">The server to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's refusal code when it refuses with a reason, with <c>PANEL_OPERATION_NOT_SUPPORTED</c> when it
    /// cannot create servers, with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin that serves the platform cannot be used, and with
    /// <c>PROVISIONING_OUTCOME_UNKNOWN</c> when the call failed and the server may exist, so the retry adopts it.
    /// </exception>
    /// <returns>
    /// A <see cref="ProvisioningResult"/> with the platform's reference for the server: <see cref="ProvisioningOutcome.Created"/>,
    /// <see cref="ProvisioningOutcome.AlreadyExists"/> for a server the platform already held under the name, or
    /// <see cref="ProvisioningOutcome.Pending"/> for one it accepted and is still building.
    /// </returns>
    public Task<ProvisioningResult> ProvisionAsync(VirtualServerProvisionOrder req, CancellationToken ct);

    /// <summary>Suspends a virtual server; one already suspended is success, so a retry is safe.</summary>
    /// <param name="req">The service, the platform's reference for the server and the reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not have the server, does not support the action or refuses, and with
    /// <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>A task that completes when the server is suspended.</returns>
    public Task SuspendAsync(SuspendAccountOrder req, CancellationToken ct);

    /// <summary>Re-activates a suspended virtual server; one already active is success, so a retry is safe.</summary>
    /// <param name="req">The service and the platform's reference for the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not have the server, does not support the action or refuses, and with
    /// <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>A task that completes when the server is active again.</returns>
    public Task UnsuspendAsync(UnsuspendAccountOrder req, CancellationToken ct);

    /// <summary>Permanently removes a virtual server; one the platform no longer has is success, so a retry is safe.</summary>
    /// <param name="req">The service, the platform's reference for the server and the reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not support the action or refuses, and with <c>PANEL_PLUGIN_UNAVAILABLE</c> when
    /// the plugin cannot be used.
    /// </exception>
    /// <returns>A task that completes when the server is removed.</returns>
    public Task TerminateAsync(TerminateAccountOrder req, CancellationToken ct);

    /// <summary>Moves a virtual server to another plan; one already on the plan is success, so a retry is safe.</summary>
    /// <param name="req">The service, the platform's reference for the server and the name of the new plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not have the server, does not support the action or refuses, and with
    /// <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>A task that completes when the server is on the new plan.</returns>
    public Task ChangePlanAsync(ChangeAccountPackageOrder req, CancellationToken ct);
}
