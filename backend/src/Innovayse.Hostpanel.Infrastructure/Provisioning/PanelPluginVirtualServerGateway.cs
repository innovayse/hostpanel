using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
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
/// <see cref="IVirtualServerGateway"/> backed by an installed virtual server plugin. Each call is one contract call through
/// <see cref="PanelPluginCaller"/>; what the plugin answers is mapped onto the port by <see cref="PanelOutcomeExtensions"/>, the table
/// the hosting panel provider uses: an operation that was done, was already done or was accepted returns normally, and every other
/// answer is a refusal with a code (<c>PANEL_OPERATION_NOT_SUPPORTED</c> for an operation the plugin does not support). Nothing the
/// plugin says, and no password, is logged.
/// </summary>
public sealed class PanelPluginVirtualServerGateway : IVirtualServerGateway
{
    /// <summary>The highest processor use a reading shows: the client's meter runs from 0 to 100.</summary>
    private const double MaxCpuPercent = 100d;

    /// <summary>The plugin that serves the server's module.</summary>
    private readonly string _pluginId;

    /// <summary>The server every call is made for.</summary>
    private readonly ServerConnectionDto _server;

    /// <summary>Activates the plugin and runs one call on it.</summary>
    private readonly PanelPluginCaller _caller;

    /// <summary>Builds the connection the plugin receives, reading the server's stored password.</summary>
    private readonly PanelConnectionReader _connections;

    /// <summary>Gives the plugin the opaque reference it sees for a client.</summary>
    private readonly IPluginReferences _references;

    /// <summary>The clock a console address's expiry is judged against.</summary>
    private readonly IClock _clock;

    /// <summary>Records an accepted but unfinished operation, a password the platform generated and a refused console address.</summary>
    private readonly ILogger<PanelPluginVirtualServerGateway> _logger;

    /// <summary>Initializes a new instance of the <see cref="PanelPluginVirtualServerGateway"/> class.</summary>
    /// <param name="pluginId">The plugin that serves the server's module.</param>
    /// <param name="server">The server every call is made for.</param>
    /// <param name="caller">Activates the plugin and runs one call on it.</param>
    /// <param name="connections">Builds the connection the plugin receives, reading the server's stored password.</param>
    /// <param name="references">Gives the plugin the opaque reference it sees for a client.</param>
    /// <param name="clock">The clock a console address's expiry is judged against.</param>
    /// <param name="logger">Records an accepted but unfinished operation, a password the platform generated and a refused console address.</param>
    public PanelPluginVirtualServerGateway(
        string pluginId,
        ServerConnectionDto server,
        PanelPluginCaller caller,
        PanelConnectionReader connections,
        IPluginReferences references,
        IClock clock,
        ILogger<PanelPluginVirtualServerGateway> logger)
    {
        _pluginId = pluginId;
        _server = server;
        _caller = caller;
        _connections = connections;
        _references = references;
        _clock = clock;
        _logger = logger;
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with the platform's refusal code when the plugin refuses with a reason, <c>PANEL_OPERATION_NOT_SUPPORTED</c> when it
    /// cannot create servers, <c>PANEL_PLUGIN_UNAVAILABLE</c> when it cannot be activated, and <c>PROVISIONING_OUTCOME_UNKNOWN</c>
    /// when it throws: the server may exist, and the retry adopts it by its name.
    /// </exception>
    public async Task<ProvisioningResult> ProvisionAsync(VirtualServerProvisionOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        ValueResult<VirtualServerInstance, PanelRefusalReason> result;
        try
        {
            result = await RunOnPlatformAsync<ValueResult<VirtualServerInstance, PanelRefusalReason>>(
                nameof(IVirtualServerPlugin.CreateServerAsync),
                (plugin, server, token) => plugin.CreateServerAsync(
                    new VirtualServerCreateContext(
                        server,
                        new PanelService(req.ServiceId, null),
                        new PanelClientRef(_references.ForClient(_pluginId, req.ClientId), req.ClientEmail, req.ClientName),
                        new PanelPackage(req.Plan),
                        req.ImageId,
                        req.Name,
                        req.RootPassword,
                        req.SshPublicKey)
                    {
                        LocationId = req.LocationId,
                    },
                    token),
                ct);
        }
        catch (PanelPluginCallException)
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN, "The virtual server plugin failed while creating the server.");
        }

        switch (result.Outcome)
        {
            case PanelOperationOutcome.Refused:
                throw new DomainRuleException(result.Reason.ToErrorCode(), "The virtual server platform refused to create the server.");
            case PanelOperationOutcome.NotSupported:
                throw new DomainRuleException(
                    HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The virtual server platform does not support creating servers.");
        }

        // A success, a server that already exists and one still being built all name the server: without a reference no later suspend,
        // unsuspend or terminate could find it, so any other answer, or none, is a failure.
        if (result.Outcome is not (PanelOperationOutcome.Succeeded or PanelOperationOutcome.AlreadyApplied or PanelOperationOutcome.Pending)
            || result.Value is not { } instance
            || string.IsNullOrWhiteSpace(instance.ProvisioningRef))
        {
            return ProvisioningResult.Refused($"The virtual server plugin answered {result.Outcome} without a server the host can use.");
        }

        // A platform that gives root no password at all answers it by flag: the host keeps and shows no password for the server, and a
        // password a misbehaving plugin sent next to the flag is dropped here, so it never reaches the service or a log.
        var sshKeyOnly = instance.SshKeyOnly;

        // A platform that cannot set the root password generates one; a retry that finds the server again may not know it.
        var assigned = sshKeyOnly || string.IsNullOrEmpty(instance.GeneratedPassword) ? null : instance.GeneratedPassword;
        if (instance.PasswordUnknown && !sshKeyOnly)
        {
            _logger.LogWarning(
                "Virtual server {ServiceId} already exists on the platform and its root password is not known to the host.", req.ServiceId);
        }

        // The server's name is the create's key, so a server found under it is this service's own: the name stands for its domain.
        return result.Outcome switch
        {
            PanelOperationOutcome.AlreadyApplied => ProvisioningResult.AlreadyExists(instance.ProvisioningRef, req.Name)
                with { AssignedPassword = assigned, SshKeyOnly = sshKeyOnly },
            PanelOperationOutcome.Pending => ProvisioningResult.Pending(instance.ProvisioningRef) with { SshKeyOnly = sshKeyOnly },
            _ => ProvisioningResult.Created(instance.ProvisioningRef) with { AssignedPassword = assigned, SshKeyOnly = sshKeyOnly },
        };
    }

    /// <inheritdoc/>
    public async Task SuspendAsync(SuspendAccountOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        await RunActionAsync(
            nameof(IVirtualServerPlugin.SuspendServerAsync),
            req.ServiceId,
            // The published SDK contract takes a non-null reason; a plugin treats blank as none.
            (plugin, server, token) => plugin.SuspendServerAsync(
                new PanelSuspendContext(server, new PanelService(req.ServiceId, req.ProvisioningRef), req.Reason ?? string.Empty), token),
            ct);
    }

    /// <inheritdoc/>
    public async Task UnsuspendAsync(UnsuspendAccountOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        await RunActionAsync(
            nameof(IVirtualServerPlugin.UnsuspendServerAsync),
            req.ServiceId,
            (plugin, server, token) => plugin.UnsuspendServerAsync(
                new PanelAccountContext(server, new PanelService(req.ServiceId, req.ProvisioningRef)), token),
            ct);
    }

    /// <inheritdoc/>
    public async Task<AccountTermination> TerminateAsync(TerminateAccountOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        // A plugin whose platform removes the server later says so with its capability, and then answers the date.
        if (_caller.Declares(_pluginId, PluginCapabilities.VirtualServerScheduledTerminate))
        {
            return await TerminateOrScheduleAsync(req, ct);
        }

        var result = await RunOnPlatformAsync<PanelActionResult>(
            nameof(IVirtualServerPlugin.TerminateServerAsync),
            (plugin, server, token) => plugin.TerminateServerAsync(
                new PanelTerminateContext(
                    server, new PanelService(req.ServiceId, req.ProvisioningRef), req.Reason ?? string.Empty), token),
            ct);

        // A server the platform does not have is gone, which is what terminating asked for, so a retry is safe.
        if (result.Outcome is PanelOperationOutcome.NotFound)
        {
            _logger.LogInformation("Terminating service {ServiceId}: the platform has no such server, so it is already gone.", req.ServiceId);
            return AccountTermination.Removed;
        }

        Finish(result, nameof(IVirtualServerPlugin.TerminateServerAsync), req.ServiceId);
        return AccountTermination.Removed;
    }

    /// <summary>Terminates through the plugin's scheduled variant and reads the date the platform removes the server.</summary>
    /// <param name="req">The service, the platform's reference for the server and the reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>When the platform removes the server, or no date when it is gone already.</returns>
    private async Task<AccountTermination> TerminateOrScheduleAsync(TerminateAccountOrder req, CancellationToken ct)
    {
        var result = await RunOnPlatformAsync<IVirtualServerScheduledTerminatePlugin, ValueResult<VirtualServerTermination, PanelRefusalReason>>(
            nameof(IVirtualServerScheduledTerminatePlugin.TerminateOrScheduleServerAsync),
            (plugin, server, token) => plugin.TerminateOrScheduleServerAsync(
                new PanelTerminateContext(
                    server, new PanelService(req.ServiceId, req.ProvisioningRef), req.Reason ?? string.Empty), token),
            ct);

        // The contract answers a server that is gone as AlreadyApplied, but a platform that lost it is still gone, which is what
        // terminating asked for, so a retry is safe.
        if (result.Outcome is PanelOperationOutcome.NotFound)
        {
            _logger.LogInformation("Terminating service {ServiceId}: the platform has no such server, so it is already gone.", req.ServiceId);
            return AccountTermination.Removed;
        }

        result.Outcome.EnsureDone(result.Reason);
        if (result.Outcome is PanelOperationOutcome.Pending)
        {
            _logger.LogInformation(
                "{Operation} for service {ServiceId} was accepted by the platform and is still being applied.",
                nameof(IVirtualServerScheduledTerminatePlugin.TerminateOrScheduleServerAsync),
                req.ServiceId);
        }

        return new AccountTermination(result.Value?.RemovalScheduledAt);
    }

    /// <inheritdoc/>
    public async Task ChangePlanAsync(ChangeAccountPackageOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        await RunActionAsync(
            nameof(IVirtualServerPlugin.ChangePlanAsync),
            req.ServiceId,
            (plugin, server, token) => plugin.ChangePlanAsync(
                new PanelChangePackageContext(server, new PanelService(req.ServiceId, req.ProvisioningRef), new PanelPackage(req.NewPackage))
                {
                    ProductOptions = req.ProductOptions,
                }, token),
            ct);
    }

    /// <inheritdoc/>
    public async Task PowerAsync(VirtualServerPowerOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        await RunActionAsync(
            req.Action switch
            {
                VirtualServerPowerAction.Start => nameof(IVirtualServerPlugin.StartServerAsync),
                VirtualServerPowerAction.Stop => nameof(IVirtualServerPlugin.StopServerAsync),
                VirtualServerPowerAction.Reboot => nameof(IVirtualServerPlugin.RebootServerAsync),
                _ => throw new ArgumentOutOfRangeException(nameof(req), req.Action, "The host does not know this power action."),
            },
            req.ServiceId,
            (plugin, server, token) =>
            {
                var context = new PanelAccountContext(server, new PanelService(req.ServiceId, req.ProvisioningRef));
                return req.Action switch
                {
                    VirtualServerPowerAction.Start => plugin.StartServerAsync(context, token),
                    VirtualServerPowerAction.Stop => plugin.StopServerAsync(context, token),
                    _ => plugin.RebootServerAsync(context, token),
                };
            },
            ct);
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin does not declare the force power off capability, and with the
    /// platform's refusal code when it refuses.
    /// </exception>
    public async Task PowerOffAsync(VirtualServerOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        if (!_caller.Declares(_pluginId, PluginCapabilities.VirtualServerPowerOff))
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The virtual server plugin does not declare the force power off.");
        }

        var operation = nameof(IVirtualServerPowerOffPlugin.PowerOffServerAsync);
        var result = await RunOnPlatformAsync<IVirtualServerPowerOffPlugin, PanelActionResult>(
            operation,
            (plugin, server, token) => plugin.PowerOffServerAsync(new PanelAccountContext(server, new PanelService(req.ServiceId, req.ProvisioningRef)), token),
            ct);
        Finish(result, operation, req.ServiceId);
    }

    /// <inheritdoc/>
    public async Task<VirtualServerPasswordDto> RebuildAsync(VirtualServerRebuildOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunOnPlatformAsync<ValueResult<VirtualServerRootPassword, PanelRefusalReason>>(
            nameof(IVirtualServerPlugin.RebuildServerAsync),
            (plugin, server, token) => plugin.RebuildServerAsync(
                new VirtualServerRebuildContext(server, new PanelService(req.ServiceId, req.ProvisioningRef), req.ImageId, req.RootPassword)
                {
                    SshPublicKey = req.SshPublicKey,
                }, token),
            ct);

        return ToPassword(result, req.RootPassword, nameof(IVirtualServerPlugin.RebuildServerAsync), req.ServiceId);
    }

    /// <inheritdoc/>
    public async Task<VirtualServerPasswordDto> ResetRootPasswordAsync(ChangeAccountPasswordOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunOnPlatformAsync<ValueResult<VirtualServerRootPassword, PanelRefusalReason>>(
            nameof(IVirtualServerPlugin.ResetRootPasswordAsync),
            (plugin, server, token) => plugin.ResetRootPasswordAsync(
                new PanelChangePasswordContext(server, new PanelService(req.ServiceId, req.ProvisioningRef), req.NewPassword), token),
            ct);

        return ToPassword(result, req.NewPassword, nameof(IVirtualServerPlugin.ResetRootPasswordAsync), req.ServiceId);
    }

    /// <inheritdoc/>
    public async Task<VirtualServerConsoleDto> CreateConsoleAsync(VirtualServerOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunOnPlatformAsync<ValueResult<VirtualServerConsole, PanelRefusalReason>>(
            nameof(IVirtualServerPlugin.CreateConsoleSessionAsync),
            (plugin, server, token) => plugin.CreateConsoleSessionAsync(
                new PanelAccountContext(server, new PanelService(req.ServiceId, req.ProvisioningRef)), token),
            ct);

        result.Outcome.EnsureDone(result.Reason);
        if (result.Value is not { } console)
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED, "The virtual server plugin answered success without a console.");
        }

        // The address and the endpoint's password are credentials for the server, so the host alone decides whether they may be handed to
        // a browser. A console is the address form, the endpoint form or both, and every form the plugin answered must pass: a refused
        // one refuses the console. Nothing of a refused address or endpoint is logged or returned, because it carries the session.
        var now = _clock.UtcNow;
        var hasUrl = !string.IsNullOrWhiteSpace(console.Url);
        var link = hasUrl ? PanelLinkRules.AcceptConsole(console.Url, console.ExpiresAt, now) : null;
        var endpoint = console.Endpoint is null ? null : PanelConsoleEndpointRules.Accept(console.Endpoint, console.ExpiresAt, now);
        var usable = (hasUrl || console.Endpoint is not null)
            && (!hasUrl || link is not null)
            && (console.Endpoint is null || endpoint is not null);
        if (!usable || console.ExpiresAt is not { } expiresAt)
        {
            _logger.LogWarning(
                "Virtual server plugin {PluginId} answered a console that has no address or endpoint, an address that is not https without user info, an endpoint with an unusable host, port or password, or an expiry that is missing, past or too far away.",
                _pluginId);
            throw new DomainRuleException(
                HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED, "The virtual server plugin answered a console the host will not hand on.");
        }

        return new VirtualServerConsoleDto(link?.AbsoluteUri ?? string.Empty, expiresAt) { Endpoint = endpoint };
    }

    /// <inheritdoc/>
    public async Task<VirtualServerUsageDto> GetUsageAsync(VirtualServerOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunOnPlatformAsync<ValueResult<VirtualServerUsage, PanelRefusalReason>>(
            nameof(IVirtualServerPlugin.GetServerUsageAsync),
            (plugin, server, token) => plugin.GetServerUsageAsync(
                new PanelAccountContext(server, new PanelService(req.ServiceId, req.ProvisioningRef)), token),
            ct);

        result.Outcome.EnsureDone(result.Reason);
        if (result.Value is not { } usage)
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.SERVICE_VIRTUAL_SERVER_UPSTREAM_FAILED, "The virtual server plugin answered success without a reading.");
        }

        // A reading is shown as it is, so a figure that cannot be one (negative, not a number) is dropped rather than drawn.
        return new VirtualServerUsageDto(
            usage.State.ToVirtualServerState(),
            usage.CpuPercent is { } cpu && double.IsFinite(cpu) ? Math.Clamp(cpu, 0d, MaxCpuPercent) : null,
            NonNegative(usage.MemoryUsedBytes),
            NonNegative(usage.MemoryLimitBytes),
            NonNegative(usage.DiskUsedBytes),
            NonNegative(usage.DiskLimitBytes),
            NonNegative(usage.BandwidthUsedBytes),
            NonNegative(usage.BandwidthLimitBytes),
            usage.ReadAt);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<VirtualServerImageDto>> ListImagesAsync(CancellationToken ct)
    {
        var result = await RunOnPlatformAsync<ValueResult<IReadOnlyList<VirtualServerImage>, PanelRefusalReason>>(
            nameof(IVirtualServerPlugin.ListImagesAsync),
            (plugin, server, token) => plugin.ListImagesAsync(new VirtualServerCatalogContext(server), token),
            ct);

        result.Outcome.EnsureDone(result.Reason);
        return (result.Value ?? []).Select(image => new VirtualServerImageDto(image.Id, image.Name)).ToList();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<VirtualServerPlanDto>> ListPlansAsync(CancellationToken ct)
    {
        var result = await RunOnPlatformAsync<ValueResult<IReadOnlyList<VirtualServerPlan>, PanelRefusalReason>>(
            nameof(IVirtualServerPlugin.ListPlansAsync),
            (plugin, server, token) => plugin.ListPlansAsync(new VirtualServerCatalogContext(server), token),
            ct);

        result.Outcome.EnsureDone(result.Reason);
        return (result.Value ?? []).Select(plan => new VirtualServerPlanDto(plan.Name, plan.CpuCores, plan.MemoryBytes, plan.DiskBytes, plan.DisplayName)).ToList();
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin does not declare the location catalogue, and with the
    /// platform's refusal code when it refuses or cannot list.
    /// </exception>
    public async Task<IReadOnlyList<VirtualServerLocationDto>> ListLocationsAsync(CancellationToken ct)
    {
        if (!_caller.Declares(_pluginId, PluginCapabilities.VirtualServerLocations))
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The virtual server plugin does not declare the location catalogue.");
        }

        var result = await RunOnPlatformAsync<IVirtualServerLocationPlugin, ValueResult<IReadOnlyList<VirtualServerLocation>, PanelRefusalReason>>(
            nameof(IVirtualServerLocationPlugin.ListLocationsAsync),
            (plugin, server, token) => plugin.ListLocationsAsync(new VirtualServerCatalogContext(server), token),
            ct);

        result.Outcome.EnsureDone(result.Reason);
        return (result.Value ?? [])
            .Select(location => new VirtualServerLocationDto(
                location.Id, location.Name, location.CountryCode, location.City, location.AvailablePlans?.ToList()))
            .ToList();
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin does not declare the listing, with the platform's refusal code
    /// when it refuses, and with <c>PANEL_REFUSED</c> when the listing does not end within <see cref="PanelPluginAccountReader.MaxPages"/> pages.
    /// </exception>
    public async Task<IReadOnlyList<VirtualServerRemoteDto>> ListServersAsync(CancellationToken ct)
    {
        if (!_caller.Declares(_pluginId, PluginCapabilities.VirtualServerList))
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The virtual server plugin does not declare the server listing.");
        }

        List<VirtualServerRemoteDto> servers = [];
        string? cursor = null;
        for (var page = 0; page < PanelPluginAccountReader.MaxPages; page++)
        {
            var listing = await RunOnPlatformAsync<IVirtualServerListPlugin, PanelAccountListResult>(
                nameof(IVirtualServerListPlugin.ListServersAsync),
                (plugin, server, token) => plugin.ListServersAsync(new PanelListAccountsContext(server, cursor), token),
                ct);

            listing.Outcome.EnsureDone(listing.Reason);
            servers.AddRange(listing.Accounts.Select(account => new VirtualServerRemoteDto(
                account.ProvisioningRef, account.Domain, account.Status.ToHostedAccountStatus(), account.PackageName)));
            if (listing.NextCursor is null)
            {
                return servers;
            }

            cursor = listing.NextCursor;
        }

        throw new DomainRuleException(HostpanelErrorCodes.PANEL_REFUSED, "The virtual server plugin kept listing servers past the page limit.");
    }

    /// <summary>Runs one call on the plugin as <see cref="IVirtualServerPlugin"/>.</summary>
    /// <typeparam name="TResult">What the call answers.</typeparam>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="call">The call on the activated plugin, given the connection to put in its context and the token it must honour.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the plugin answered.</returns>
    private Task<TResult> RunOnPlatformAsync<TResult>(
        string operation, Func<IVirtualServerPlugin, PanelServerConnection, CancellationToken, Task<TResult>> call, CancellationToken ct)
    {
        return RunOnPlatformAsync<IVirtualServerPlugin, TResult>(operation, call, ct);
    }

    /// <summary>
    /// Runs one call on the plugin as the contract the call belongs to. The server's stored password is read only once the plugin is
    /// resolved, available and inside its time limit, so a plugin that is off, missing or broken never costs a read of it and never sees it.
    /// </summary>
    /// <typeparam name="TContract">The plugin contract the call is on.</typeparam>
    /// <typeparam name="TResult">What the call answers.</typeparam>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="call">The call on the activated plugin, given the connection to put in its context and the token it must honour.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the plugin answered.</returns>
    private Task<TResult> RunOnPlatformAsync<TContract, TResult>(
        string operation, Func<TContract, PanelServerConnection, CancellationToken, Task<TResult>> call, CancellationToken ct)
        where TContract : class
    {
        return _caller.RunAsync<TContract, TResult>(
            _pluginId, operation, async (plugin, token) => await call(plugin, await _connections.ReadAsync(_server, token), token), ct);
    }

    /// <summary>Runs one operation that answers with a <see cref="PanelActionResult"/> and maps the answer onto the port.</summary>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="serviceId">The service the operation is for, for the log.</param>
    /// <param name="call">The call on the activated plugin, given the connection to put in its context and the token it must honour.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the plugin did the work, found it done or accepted it.</returns>
    private async Task RunActionAsync(
        string operation,
        int serviceId,
        Func<IVirtualServerPlugin, PanelServerConnection, CancellationToken, Task<PanelActionResult>> call,
        CancellationToken ct)
    {
        var result = await RunOnPlatformAsync(operation, call, ct);
        Finish(result, operation, serviceId);
    }

    /// <summary>
    /// Maps one answer onto the port (see <see cref="PanelOutcomeExtensions.EnsureDone"/>) and records an accepted but unfinished
    /// operation. The platform already holds the state the caller wanted and nothing waits on it, so
    /// <see cref="PanelOperationOutcome.Pending"/> is success here; only creating a server has follow up state.
    /// </summary>
    /// <param name="result">How the plugin answered.</param>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="serviceId">The service the operation is for, for the log.</param>
    private void Finish(PanelActionResult result, string operation, int serviceId)
    {
        result.Outcome.EnsureDone(result.Reason);
        if (result.Outcome is PanelOperationOutcome.Pending)
        {
            _logger.LogInformation("{Operation} for service {ServiceId} was accepted by the platform and is still being applied.", operation, serviceId);
        }
    }

    /// <summary>
    /// Maps the answer to a rebuild or a reset onto the password the client is shown: the one the platform generated when it could not
    /// set the requested one, otherwise the requested one it applied, and none when the platform answers that root has no password and the
    /// server is reached only with its SSH key. Nothing of it is logged.
    /// </summary>
    /// <param name="result">How the plugin answered.</param>
    /// <param name="requested">The password the host asked the platform to set.</param>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="serviceId">The service the operation is for, for the log.</param>
    /// <returns>The root password the server has.</returns>
    private VirtualServerPasswordDto ToPassword(
        ValueResult<VirtualServerRootPassword, PanelRefusalReason> result, string requested, string operation, int serviceId)
    {
        result.Outcome.EnsureDone(result.Reason);
        if (result.Outcome is PanelOperationOutcome.Pending)
        {
            _logger.LogInformation("{Operation} for service {ServiceId} was accepted by the platform and is still being applied.", operation, serviceId);
        }

        // A platform that gives root no password applied none of the requested one: nothing is answered, kept or shown for it.
        if (result.Value?.SshKeyOnly == true)
        {
            return VirtualServerPasswordDto.KeyOnly;
        }

        var generated = result.Value?.GeneratedPassword;
        return new VirtualServerPasswordDto(string.IsNullOrEmpty(generated) ? requested : generated);
    }

    /// <summary>Drops a size or a count a platform cannot have: a negative one.</summary>
    /// <param name="value">What the plugin reported.</param>
    /// <returns>The value, or <see langword="null"/> when it is missing or negative.</returns>
    private static long? NonNegative(long? value)
    {
        return value is >= 0 ? value : null;
    }
}
