using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Licences;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Application.Provisioning.Common;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Domain.Provisioning.Enums;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Infrastructure.Provisioning.Extensions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>
/// <see cref="ILicenceGateway"/> backed by an installed licence provider plugin. Each call is one contract call through
/// <see cref="PanelPluginCaller"/>; what the plugin answers is mapped onto the port by <see cref="PanelOutcomeExtensions"/>, the table
/// the hosting panel provider uses. Nothing the plugin says, no credential of the reseller account and no licence key is logged or
/// returned: the key is never read from the plugin's answer.
/// </summary>
public sealed class PanelPluginLicenceGateway : ILicenceGateway
{
    /// <summary>The plugin that serves the server's module.</summary>
    private readonly string _pluginId;

    /// <summary>The reseller account every call is made for.</summary>
    private readonly ServerConnectionDto _server;

    /// <summary>Activates the plugin and runs one call on it.</summary>
    private readonly PanelPluginCaller _caller;

    /// <summary>Builds the connection the plugin receives, reading the server's stored credentials.</summary>
    private readonly PanelConnectionReader _connections;

    /// <summary>Gives the plugin the opaque reference it sees for a client.</summary>
    private readonly IPluginReferences _references;

    /// <summary>Records an accepted but unfinished operation and a licence that is not active.</summary>
    private readonly ILogger<PanelPluginLicenceGateway> _logger;

    /// <summary>Initializes a new instance of the <see cref="PanelPluginLicenceGateway"/> class.</summary>
    /// <param name="pluginId">The plugin that serves the server's module.</param>
    /// <param name="server">The reseller account every call is made for.</param>
    /// <param name="caller">Activates the plugin and runs one call on it.</param>
    /// <param name="connections">Builds the connection the plugin receives, reading the server's stored credentials.</param>
    /// <param name="references">Gives the plugin the opaque reference it sees for a client.</param>
    /// <param name="logger">Records an accepted but unfinished operation and a licence that is not active.</param>
    public PanelPluginLicenceGateway(
        string pluginId,
        ServerConnectionDto server,
        PanelPluginCaller caller,
        PanelConnectionReader connections,
        IPluginReferences references,
        ILogger<PanelPluginLicenceGateway> logger)
    {
        _pluginId = pluginId;
        _server = server;
        _caller = caller;
        _connections = connections;
        _references = references;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with the vendor's refusal code when the plugin refuses with a reason, <c>PANEL_OPERATION_NOT_SUPPORTED</c> when it cannot
    /// issue, <c>PANEL_PLUGIN_UNAVAILABLE</c> when it cannot be activated, and <c>PROVISIONING_OUTCOME_UNKNOWN</c> when it throws or times
    /// out: the licence may exist, and the retry finds it again by the stable reference.
    /// </exception>
    public async Task<ProvisioningResult> IssueAsync(LicenceIssueOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        if (!LicenceBinding.TryParse(req.Binding, out var binding))
        {
            throw new DomainRuleException(HostpanelErrorCodes.LICENCE_BINDING_INVALID, "The licence binding is not a public address or a host name.");
        }

        ValueResult<LicenceDetails, PanelRefusalReason> result;
        try
        {
            result = await RunAsync<ValueResult<LicenceDetails, PanelRefusalReason>>(
                nameof(ILicenceProviderPlugin.IssueLicenceAsync),
                (plugin, server, token) => plugin.IssueLicenceAsync(
                    new LicenceIssueContext(
                        server,
                        new PanelService(req.ServiceId, null),
                        new PanelClientRef(_references.ForClient(_pluginId, req.ClientId), req.ClientEmail, req.ClientName),
                        req.ProductId,
                        binding,
                        req.Reference),
                    token),
                ct);
        }
        catch (PanelPluginCallException)
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN, "The licence plugin failed while issuing the licence.");
        }

        switch (result.Outcome)
        {
            case PanelOperationOutcome.Refused:
                throw new DomainRuleException(result.Reason.ToErrorCode(), "The licence vendor refused to issue the licence.");
            case PanelOperationOutcome.NotSupported:
                throw new DomainRuleException(
                    HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The licence vendor does not support issuing licences.");
        }

        // Without the vendor's reference no later suspend, unsuspend, rebind or cancel could find the licence.
        if (result.Outcome is not (PanelOperationOutcome.Succeeded or PanelOperationOutcome.AlreadyApplied or PanelOperationOutcome.Pending)
            || result.Value is not { } licence
            || string.IsNullOrWhiteSpace(licence.ProvisioningRef))
        {
            return ProvisioningResult.Refused($"The licence plugin answered {result.Outcome} without a licence the host can use.");
        }

        // A licence the vendor is still issuing never activates the service, whatever the operation outcome says.
        if (result.Outcome is PanelOperationOutcome.Pending || licence.Status is LicenceStatus.Pending)
        {
            return ProvisioningResult.Pending(licence.ProvisioningRef);
        }

        if (licence.Status is not LicenceStatus.Active)
        {
            _logger.LogWarning(
                "Licence of service {ServiceId} was issued by the vendor in state {Status}, which does not activate a service.",
                req.ServiceId, licence.Status);
            return ProvisioningResult.Refused($"The licence vendor answered a licence in state {licence.Status}.");
        }

        return result.Outcome is PanelOperationOutcome.AlreadyApplied
            ? ProvisioningResult.AlreadyExists(licence.ProvisioningRef, licence.Binding.Value)
            : ProvisioningResult.Created(licence.ProvisioningRef);
    }

    /// <inheritdoc/>
    public async Task<LicenceInfo> GetAsync(LicenceOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunAsync<ValueResult<LicenceDetails, PanelRefusalReason>>(
            nameof(ILicenceProviderPlugin.GetLicenceAsync),
            (plugin, server, token) => plugin.GetLicenceAsync(
                new PanelAccountContext(server, new PanelService(req.ServiceId, req.ProvisioningRef)), token),
            ct);

        return ToInfo(result, nameof(ILicenceProviderPlugin.GetLicenceAsync), req.ServiceId);
    }

    /// <inheritdoc/>
    public async Task<LicenceInfo> RebindAsync(LicenceRebindOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        if (!LicenceBinding.TryParse(req.Binding, out var binding))
        {
            throw new DomainRuleException(HostpanelErrorCodes.LICENCE_BINDING_INVALID, "The licence binding is not a public address or a host name.");
        }

        var result = await RunAsync<ValueResult<LicenceDetails, PanelRefusalReason>>(
            nameof(ILicenceProviderPlugin.RebindLicenceAsync),
            (plugin, server, token) => plugin.RebindLicenceAsync(
                new LicenceRebindContext(server, new PanelService(req.ServiceId, req.ProvisioningRef), req.ProductId, binding, req.Reference), token),
            ct);

        return ToInfo(result, nameof(ILicenceProviderPlugin.RebindLicenceAsync), req.ServiceId);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A vendor without a suspend (<see cref="PanelOperationOutcome.NotSupported"/>) is not an error: the host still suspends the service on
    /// its own side (status, client area), the licence keeps running at the vendor, and it is cancelled when the service is terminated.
    /// </remarks>
    public async Task SuspendAsync(SuspendAccountOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunAsync<PanelActionResult>(
            nameof(ILicenceProviderPlugin.SuspendLicenceAsync),
            // The published SDK contract takes a non-null reason; a plugin treats blank as none.
            (plugin, server, token) => plugin.SuspendLicenceAsync(
                new PanelSuspendContext(server, new PanelService(req.ServiceId, req.ProvisioningRef), req.Reason ?? string.Empty), token),
            ct);
        FinishHostSideToggle(result, nameof(ILicenceProviderPlugin.SuspendLicenceAsync), req.ServiceId);
    }

    /// <inheritdoc/>
    /// <remarks>A vendor without an unsuspend (<see cref="PanelOperationOutcome.NotSupported"/>) is not an error, as for <see cref="SuspendAsync"/>.</remarks>
    public async Task UnsuspendAsync(UnsuspendAccountOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunAsync<PanelActionResult>(
            nameof(ILicenceProviderPlugin.UnsuspendLicenceAsync),
            (plugin, server, token) => plugin.UnsuspendLicenceAsync(
                new PanelAccountContext(server, new PanelService(req.ServiceId, req.ProvisioningRef)), token),
            ct);
        FinishHostSideToggle(result, nameof(ILicenceProviderPlugin.UnsuspendLicenceAsync), req.ServiceId);
    }

    /// <inheritdoc/>
    public async Task CancelAsync(TerminateAccountOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunAsync<PanelActionResult>(
            nameof(ILicenceProviderPlugin.CancelLicenceAsync),
            (plugin, server, token) => plugin.CancelLicenceAsync(
                new PanelTerminateContext(server, new PanelService(req.ServiceId, req.ProvisioningRef), req.Reason ?? string.Empty), token),
            ct);

        // A licence the vendor does not have is gone, which is what cancelling asked for, so a retry is safe.
        if (result.Outcome is PanelOperationOutcome.NotFound)
        {
            _logger.LogInformation("Cancelling the licence of service {ServiceId}: the vendor has no such licence, so it is already gone.", req.ServiceId);
            return;
        }

        Finish(result, nameof(ILicenceProviderPlugin.CancelLicenceAsync), req.ServiceId);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<LicenceProductDto>> ListProductsAsync(CancellationToken ct)
    {
        var result = await RunAsync<ValueResult<IReadOnlyList<LicenceProduct>, PanelRefusalReason>>(
            nameof(ILicenceProviderPlugin.ListLicenceProductsAsync),
            (plugin, server, token) => plugin.ListLicenceProductsAsync(new LicenceCatalogContext(server), token),
            ct);

        result.Outcome.EnsureDone(result.Reason);
        return (result.Value ?? [])
            .Select(product => new LicenceProductDto(product.Id, product.Name, product.Bindings.Select(ToBindingType).Distinct().ToList()))
            .ToList();
    }

    /// <summary>Maps the plugin's binding kind onto the host's.</summary>
    /// <param name="kind">The plugin's kind.</param>
    /// <returns>The host's kind.</returns>
    private static LicenceBindingType ToBindingType(LicenceBindingKind kind)
    {
        return kind is LicenceBindingKind.IpAddress ? LicenceBindingType.IpAddress : LicenceBindingType.Hostname;
    }

    /// <summary>Maps the plugin's licence state onto the host's.</summary>
    /// <param name="status">The plugin's state.</param>
    /// <returns>The host's state.</returns>
    private static LicenceState ToState(LicenceStatus status)
    {
        return status switch
        {
            LicenceStatus.Active => LicenceState.Active,
            LicenceStatus.Pending => LicenceState.Pending,
            LicenceStatus.Suspended => LicenceState.Suspended,
            LicenceStatus.Expired => LicenceState.Expired,
            LicenceStatus.Cancelled => LicenceState.Cancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "The host does not know this licence status."),
        };
    }

    /// <summary>
    /// Maps a read or a rebind answer onto <see cref="LicenceInfo"/>. The licence key the plugin may hold is not copied, so nothing
    /// above this gateway can log, store or return it.
    /// </summary>
    /// <param name="result">How the plugin answered.</param>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="serviceId">The service the operation is for, for the log.</param>
    /// <returns>The licence.</returns>
    private LicenceInfo ToInfo(ValueResult<LicenceDetails, PanelRefusalReason> result, string operation, int serviceId)
    {
        result.Outcome.EnsureDone(result.Reason);
        if (result.Value is not { } licence || string.IsNullOrWhiteSpace(licence.ProvisioningRef))
        {
            _logger.LogWarning("{Operation} for service {ServiceId} answered {Outcome} without a licence.", operation, serviceId, result.Outcome);
            throw new DomainRuleException(HostpanelErrorCodes.PANEL_REFUSED, "The licence vendor answered without a licence.");
        }

        return new LicenceInfo(
            licence.ProvisioningRef, licence.ProductId, licence.Binding.Value, ToBindingType(licence.Binding.Kind), ToState(licence.Status), licence.ExpiresAt);
    }

    /// <summary>
    /// Runs one call on the plugin as <see cref="ILicenceProviderPlugin"/>. The account's stored credentials are read only once the plugin
    /// is resolved, available and inside its time limit, so a plugin that is off, missing or broken never costs a read of them.
    /// </summary>
    /// <typeparam name="TResult">What the call answers.</typeparam>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="call">The call on the activated plugin, given the connection to put in its context and the token it must honour.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the plugin answered.</returns>
    private Task<TResult> RunAsync<TResult>(
        string operation, Func<ILicenceProviderPlugin, PanelServerConnection, CancellationToken, Task<TResult>> call, CancellationToken ct)
    {
        return _caller.RunAsync<ILicenceProviderPlugin, TResult>(
            _pluginId, operation, async (plugin, token) => await call(plugin, await _connections.ReadAsync(_server, token), token), ct);
    }

    /// <summary>
    /// Maps a suspend or unsuspend answer: like <see cref="Finish"/>, except that a vendor without the operation returns normally, so the
    /// host applies the change on its own side only.
    /// </summary>
    /// <param name="result">How the plugin answered.</param>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="serviceId">The service the operation is for, for the log.</param>
    private void FinishHostSideToggle(PanelActionResult result, string operation, int serviceId)
    {
        if (result.Outcome is PanelOperationOutcome.NotSupported)
        {
            _logger.LogInformation(
                "{Operation} for service {ServiceId} is not supported by the licence vendor; the host applies it on its own side only.",
                operation, serviceId);
            return;
        }

        Finish(result, operation, serviceId);
    }

    /// <summary>Maps one action answer onto the port and records an accepted but unfinished operation.</summary>
    /// <param name="result">How the plugin answered.</param>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="serviceId">The service the operation is for, for the log.</param>
    private void Finish(PanelActionResult result, string operation, int serviceId)
    {
        result.Outcome.EnsureDone(result.Reason);
        if (result.Outcome is PanelOperationOutcome.Pending)
        {
            _logger.LogInformation("{Operation} for service {ServiceId} was accepted by the vendor and is still being applied.", operation, serviceId);
        }
    }
}
