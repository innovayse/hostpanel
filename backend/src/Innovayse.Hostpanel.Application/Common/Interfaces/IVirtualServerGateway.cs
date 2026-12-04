using Innovayse.Hostpanel.Application.Provisioning.Common;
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

    /// <summary>
    /// Removes a virtual server, or has the platform remove it later when it can only cancel the contract. One the platform no longer
    /// has is success, so a retry is safe. The caller never repeats a terminate whose answer it has recorded.
    /// </summary>
    /// <param name="req">The service, the platform's reference for the server and the reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not support the action or refuses, and with <c>PANEL_PLUGIN_UNAVAILABLE</c> when
    /// the plugin cannot be used.
    /// </exception>
    /// <returns>When the platform removes the server, or no date when it is removed already.</returns>
    public Task<AccountTermination> TerminateAsync(TerminateAccountOrder req, CancellationToken ct);

    /// <summary>Moves a virtual server to another plan; one already on the plan is success, so a retry is safe.</summary>
    /// <param name="req">The service, the platform's reference for the server and the name of the new plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not have the server, does not support the action or refuses, and with
    /// <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>A task that completes when the server is on the new plan.</returns>
    public Task ChangePlanAsync(ChangeAccountPackageOrder req, CancellationToken ct);

    /// <summary>Powers a virtual server on or off, or restarts it; one already in the wanted state is success, so a retry is safe.</summary>
    /// <param name="req">The service, the platform's reference for the server and the power action.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not have the server, does not support the action or refuses, and with
    /// <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>A task that completes when the platform did the work, found it done or accepted it.</returns>
    public Task PowerAsync(VirtualServerPowerOrder req, CancellationToken ct);

    /// <summary>
    /// Cuts the power of a virtual server at once, without letting the guest shut down; one already off is success, so a retry is safe.
    /// <see cref="PowerAsync"/> with <see cref="VirtualServerPowerAction.Stop"/> is the graceful shutdown.
    /// </summary>
    /// <param name="req">The service and the platform's reference for the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin does not declare the capability, with the platform's code when it
    /// does not have the server or refuses, and with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>A task that completes when the platform did the work, found it done or accepted it.</returns>
    public Task PowerOffAsync(VirtualServerOrder req, CancellationToken ct);

    /// <summary>Reinstalls a virtual server from an image, which erases its disk. Not idempotent: every call erases the disk again.</summary>
    /// <param name="req">The service, the platform's reference for the server, the image and the root password to set.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not have the server, does not know the image, does not support the action or
    /// refuses, and with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>The root password the rebuilt server has: the one the platform generated, or else the one in <paramref name="req"/>.</returns>
    public Task<VirtualServerPasswordDto> RebuildAsync(VirtualServerRebuildOrder req, CancellationToken ct);

    /// <summary>Sets the root password of a virtual server.</summary>
    /// <param name="req">The service, the platform's reference for the server and the new password.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not have the server, rejects the password, does not support the action or refuses,
    /// and with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>The root password the server has: the one the platform generated, or else the one in <paramref name="req"/>.</returns>
    public Task<VirtualServerPasswordDto> ResetRootPasswordAsync(ChangeAccountPasswordOrder req, CancellationToken ct);

    /// <summary>Opens a web console session on a virtual server. Every call issues a new address.</summary>
    /// <param name="req">The service and the platform's reference for the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not have the server, does not support consoles or refuses, with
    /// <c>SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED</c> when the address is not an https address without user info, or has no expiry, an
    /// expiry that has passed or one beyond the host's cap, and with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>The address and when it expires; a secret the caller hands to the client once.</returns>
    public Task<VirtualServerConsoleDto> CreateConsoleAsync(VirtualServerOrder req, CancellationToken ct);

    /// <summary>Reads the state and resource use of a virtual server.</summary>
    /// <param name="req">The service and the platform's reference for the server.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not have the server, does not support the read or refuses, and with
    /// <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>The reading; a figure the platform does not report is <see langword="null"/>.</returns>
    public Task<VirtualServerUsageDto> GetUsageAsync(VirtualServerOrder req, CancellationToken ct);

    /// <summary>Lists the images a virtual server on this platform can be created or rebuilt from.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not support the read or refuses, and with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the
    /// plugin cannot be used.
    /// </exception>
    /// <returns>The images, each listed once.</returns>
    public Task<IReadOnlyList<VirtualServerImageDto>> ListImagesAsync(CancellationToken ct);

    /// <summary>Lists the plans a virtual server on this platform can be sized by.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with the platform's code when it does not support the read or refuses, and with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the
    /// plugin cannot be used.
    /// </exception>
    /// <returns>The plans, each listed once.</returns>
    public Task<IReadOnlyList<VirtualServerPlanDto>> ListPlansAsync(CancellationToken ct);

    /// <summary>Lists the locations a virtual server on this platform can be created in, with the plans each one offers when the platform says.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin does not declare the location catalogue or says it cannot list,
    /// with the platform's refusal code when it refuses, and with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>The locations, each listed once.</returns>
    public Task<IReadOnlyList<VirtualServerLocationDto>> ListLocationsAsync(CancellationToken ct);

    /// <summary>Lists every virtual server the platform holds, for reconciling the host's services against it. Read only.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">
    /// Thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin does not declare the listing or says it cannot list, with the
    /// platform's refusal code when it refuses, and with <c>PANEL_PLUGIN_UNAVAILABLE</c> when the plugin cannot be used.
    /// </exception>
    /// <returns>The servers, each listed once.</returns>
    public Task<IReadOnlyList<VirtualServerRemoteDto>> ListServersAsync(CancellationToken ct);
}
