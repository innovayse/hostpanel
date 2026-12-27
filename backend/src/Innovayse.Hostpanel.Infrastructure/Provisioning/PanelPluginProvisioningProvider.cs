using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;
using Innovayse.Hostpanel.Infrastructure.Plugins;
using Innovayse.Hostpanel.Infrastructure.Provisioning.Extensions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Infrastructure.Provisioning;

/// <summary>
/// <see cref="IProvisioningProvider"/> backed by an installed hosting panel plugin, so every handler that provisions reaches a panel
/// through the one port whether the panel is driven by the host or by a plugin. Each call is one contract call through
/// <see cref="PanelPluginCaller"/>; what the plugin answers is mapped onto the port by <see cref="PanelOutcomeExtensions"/>: an
/// operation that was done, was already done or was accepted returns normally, and every other answer is a refusal with a panel code.
/// </summary>
public sealed class PanelPluginProvisioningProvider : IProvisioningProvider
{
    /// <summary>
    /// The seconds the creation of an account may take. A panel sets up the home directory, the web server, mail and often a
    /// certificate before it answers, which on a real server regularly passes the limit of an ordinary plugin call.
    /// </summary>
    private const int CreateTimeoutSeconds = 120;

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

    /// <summary>Records an accepted but unfinished operation.</summary>
    private readonly ILogger<PanelPluginProvisioningProvider> _logger;

    /// <summary>Initializes a new instance of the <see cref="PanelPluginProvisioningProvider"/> class.</summary>
    /// <param name="pluginId">The plugin that serves the server's module.</param>
    /// <param name="server">The server every call is made for.</param>
    /// <param name="caller">Activates the plugin and runs one call on it.</param>
    /// <param name="connections">Builds the connection the plugin receives, reading the server's stored password.</param>
    /// <param name="references">Gives the plugin the opaque reference it sees for a client.</param>
    /// <param name="logger">Records an accepted but unfinished operation.</param>
    public PanelPluginProvisioningProvider(
        string pluginId,
        ServerConnectionDto server,
        PanelPluginCaller caller,
        PanelConnectionReader connections,
        IPluginReferences references,
        ILogger<PanelPluginProvisioningProvider> logger)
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
    /// Thrown with the panel's refusal code when the plugin refuses with a reason, <c>PANEL_PLUGIN_UNAVAILABLE</c> when it cannot be
    /// activated, <c>PRODUCT_RESELLER_NOT_SUPPORTED</c> when a reseller is asked of a plugin that does not declare
    /// <c>provisioningPanelReseller</c>, and <c>PROVISIONING_OUTCOME_UNKNOWN</c> when it throws: the account may exist, and the retry adopts it.
    /// </exception>
    public async Task<ProvisioningResult> ProvisionAsync(ProvisionAccountOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        // A reseller is never quietly created as an ordinary account: a plugin that does not declare the capability refuses the order,
        // before it is called, so no account is left that the operator did not ask for.
        if (req.AsReseller && !_caller.Declares(_pluginId, PluginCapabilities.ProvisioningPanelReseller))
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PRODUCT_RESELLER_NOT_SUPPORTED, "The panel plugin does not support reseller accounts.");
        }

        PanelCreateResult result;
        try
        {
            PanelCreateAccountContext ContextFor(PanelServerConnection server) => new(
                server,
                new PanelService(req.ServiceId, null),
                new PanelClientRef(_references.ForClient(_pluginId, req.ClientId), req.ClientEmail, req.ClientName),
                new PanelPackage(req.Package),
                req.DomainName,
                req.Username,
                req.Password)
            {
                ProductOptions = req.ProductOptions,
            };

            result = req.AsReseller
                ? await RunOnPanelAsync<IProvisioningPanelResellerPlugin, PanelCreateResult>(
                    nameof(IProvisioningPanelResellerPlugin.CreateResellerAsync),
                    (plugin, server, token) => plugin.CreateResellerAsync(ContextFor(server), token),
                    ct,
                    CreateTimeoutSeconds)
                : await RunOnPanelAsync<IProvisioningPanelPlugin, PanelCreateResult>(
                    nameof(IProvisioningPanelPlugin.CreateAccountAsync),
                    (plugin, server, token) => plugin.CreateAccountAsync(ContextFor(server), token),
                    ct,
                    CreateTimeoutSeconds);
        }
        catch (PanelPluginCallException)
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PROVISIONING_OUTCOME_UNKNOWN, "The panel plugin failed while creating the account.");
        }

        if (result.Outcome is PanelOperationOutcome.Refused)
        {
            throw new DomainRuleException(result.Reason.ToErrorCode(), "The control panel refused to create the account.");
        }

        // A success, an account that already exists and an account still being created all name the account: without a
        // reference no later suspend, unsuspend or terminate could find it, so that answer is a failure.
        if (result.Outcome is not (PanelOperationOutcome.Succeeded or PanelOperationOutcome.AlreadyApplied or PanelOperationOutcome.Pending)
            || string.IsNullOrWhiteSpace(result.ProvisioningRef))
        {
            return ProvisioningResult.Refused($"The panel plugin answered {result.Outcome} without an account the host can use.");
        }

        // A panel that cannot name the domain of the account it already holds (the answer to a retry after a pending create, for one)
        // leaves it to the host's own record: the service's domain is the only one this call asked it to create the account for.
        return result.Outcome switch
        {
            PanelOperationOutcome.AlreadyApplied => ProvisioningResult.AlreadyExists(result.ProvisioningRef, result.ExistingDomain ?? req.DomainName),
            PanelOperationOutcome.Pending => ProvisioningResult.Pending(result.ProvisioningRef),
            _ => ProvisioningResult.Created(result.ProvisioningRef),
        };
    }

    /// <inheritdoc/>
    public async Task SuspendAsync(SuspendAccountOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        await RunActionAsync(
            nameof(IProvisioningPanelPlugin.SuspendAccountAsync),
            req.ServiceId,
            // The published SDK contract takes a non-null reason; a plugin treats blank as none.
            (plugin, server, token) => plugin.SuspendAccountAsync(
                new PanelSuspendContext(
                    server, new PanelService(req.ServiceId, req.ProvisioningRef), req.Reason ?? string.Empty), token),
            ct);
    }

    /// <inheritdoc/>
    public async Task UnsuspendAsync(UnsuspendAccountOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        await RunActionAsync(
            nameof(IProvisioningPanelPlugin.UnsuspendAccountAsync),
            req.ServiceId,
            (plugin, server, token) => plugin.UnsuspendAccountAsync(
                new PanelAccountContext(server, new PanelService(req.ServiceId, req.ProvisioningRef)), token),
            ct);
    }

    /// <inheritdoc/>
    public async Task TerminateAsync(TerminateAccountOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunOnPanelAsync<IProvisioningPanelPlugin, PanelActionResult>(
            nameof(IProvisioningPanelPlugin.TerminateAccountAsync),
            (plugin, server, token) => plugin.TerminateAccountAsync(
                new PanelTerminateContext(
                    server, new PanelService(req.ServiceId, req.ProvisioningRef), req.Reason ?? string.Empty), token),
            ct);

        // An account the panel does not have is gone, which is what terminating asked for, so a retry is safe.
        if (result.Outcome is PanelOperationOutcome.NotFound)
        {
            _logger.LogInformation("Terminating service {ServiceId}: the panel has no such account, so it is already gone.", req.ServiceId);
            return;
        }

        Finish(result.Outcome, result.Reason, nameof(IProvisioningPanelPlugin.TerminateAccountAsync), req.ServiceId);
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin does not declare the login capability, and with the
    /// panel's refusal code when it refuses.
    /// </exception>
    public async Task<ServiceCredentials> GetCredentialsAsync(AccountCredentialsOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        if (!_caller.Declares(_pluginId, PluginCapabilities.ProvisioningPanelLogin))
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The panel plugin does not declare the login capability.");
        }

        var result = await RunOnPanelAsync<IProvisioningPanelLoginPlugin, ValueResult<PanelLoginDetails, PanelRefusalReason>>(
            nameof(IProvisioningPanelLoginPlugin.GetLoginDetailsAsync),
            (plugin, server, token) => plugin.GetLoginDetailsAsync(
                new PanelAccountContext(server, new PanelService(req.ServiceId, req.ProvisioningRef)), token),
            ct);

        result.Outcome.EnsureDone(result.Reason);
        if (result.Value is not { } details)
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.SERVICE_CREDENTIALS_UPSTREAM_FAILED, "The panel plugin answered success without login details.");
        }

        // The sign in page is shown to a person who opens it by hand, so only an http or https address without user info passes.
        if (PanelLinkRules.AcceptLoginPage(details.LoginUrl) is null)
        {
            _logger.LogWarning("Panel plugin {PluginId} answered a sign in page that is not an http or https address.", _pluginId);
            throw new DomainRuleException(
                HostpanelErrorCodes.SERVICE_CREDENTIALS_UPSTREAM_FAILED, "The panel plugin answered a sign in page that is not a web address.");
        }

        return new ServiceCredentials(
            details.Username, details.Password, details.Domain ?? string.Empty, details.ServerIp ?? _server.IpAddress ?? _server.Hostname, details.LoginUrl);
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with <c>SERVICE_PANEL_SSO_URL_UPSTREAM_FAILED</c> when the plugin answers an address that is not an https address with
    /// no user info on the server's own host (the host name, or the host its API is dialled at), and with the panel's refusal code
    /// when it refuses.
    /// </exception>
    public async Task<string> GetPanelSsoUrlAsync(PanelSsoOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        var result = await RunOnPanelAsync<IProvisioningPanelPlugin, PanelSsoResult>(
            nameof(IProvisioningPanelPlugin.CreateSsoLinkAsync),
            (plugin, server, token) => plugin.CreateSsoLinkAsync(
                new PanelSsoContext(server, new PanelService(req.ServiceId, req.ProvisioningRef), req.CallerIp), token),
            ct);

        result.Outcome.EnsureDone(result.Reason);

        // The link is handed to a browser, so the host alone decides whether it may be: https, no user info, on the server's own
        // host. Nothing of a rejected link is logged or returned, because it can carry a one time token.
        var link = PanelLinkRules.Accept(result.Url, _server.Hostname, _server.ApiEndpointHost);
        if (link is null)
        {
            _logger.LogWarning("Panel plugin {PluginId} answered a sign in link that is not an https address on the server's own host.", _pluginId);
            throw new DomainRuleException(
                HostpanelErrorCodes.SERVICE_PANEL_SSO_URL_UPSTREAM_FAILED, "The panel plugin answered a sign in link that is not on the server.");
        }

        return link.AbsoluteUri;
    }

    /// <inheritdoc/>
    public async Task ChangePasswordAsync(ChangeAccountPasswordOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        await RunActionAsync(
            nameof(IProvisioningPanelPlugin.ChangePasswordAsync),
            req.ServiceId,
            (plugin, server, token) => plugin.ChangePasswordAsync(
                new PanelChangePasswordContext(server, new PanelService(req.ServiceId, req.ProvisioningRef), req.NewPassword), token),
            ct);
    }

    /// <inheritdoc/>
    public async Task ChangePackageAsync(ChangeAccountPackageOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        await RunActionAsync(
            nameof(IProvisioningPanelPlugin.ChangePackageAsync),
            req.ServiceId,
            (plugin, server, token) => plugin.ChangePackageAsync(
                new PanelChangePackageContext(server, new PanelService(req.ServiceId, req.ProvisioningRef), new PanelPackage(req.NewPackage))
                {
                    ProductOptions = req.ProductOptions,
                }, token),
            ct);
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin does not declare the reinstall, and with the panel's refusal
    /// code when it refuses or does not hold the account.
    /// </exception>
    public async Task ReinstallAsync(ReinstallAccountOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        if (!_caller.Declares(_pluginId, PluginCapabilities.ProvisioningPanelReinstall))
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The panel plugin does not declare the reinstall.");
        }

        var result = await RunOnPanelAsync<IProvisioningPanelReinstallPlugin, PanelActionResult>(
            nameof(IProvisioningPanelReinstallPlugin.ReinstallAccountAsync),
            (plugin, server, token) => plugin.ReinstallAccountAsync(
                new PanelAccountContext(server, new PanelService(req.ServiceId, req.ProvisioningRef)), token),
            ct);
        Finish(result.Outcome, result.Reason, nameof(IProvisioningPanelReinstallPlugin.ReinstallAccountAsync), req.ServiceId);
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin does not declare the single account read, with
    /// <c>PANEL_ACCOUNT_NOT_FOUND</c> when the panel holds no such account, with the panel's refusal code when it refuses, and with
    /// <c>SERVICE_PANEL_SYNC_UPSTREAM_FAILED</c> when it answers success without an account.
    /// </exception>
    public async Task<HostedAccountState> GetAccountAsync(AccountStateOrder req, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(req);

        if (!_caller.Declares(_pluginId, PluginCapabilities.ProvisioningPanelAccount))
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The panel plugin does not declare the single account read.");
        }

        var result = await RunOnPanelAsync<IProvisioningPanelAccountPlugin, ValueResult<PanelAccount, PanelRefusalReason>>(
            nameof(IProvisioningPanelAccountPlugin.GetAccountAsync),
            (plugin, server, token) => plugin.GetAccountAsync(
                new PanelAccountContext(server, new PanelService(req.ServiceId, req.ProvisioningRef)), token),
            ct);

        result.Outcome.EnsureDone(result.Reason);
        if (result.Value is not { } account)
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.SERVICE_PANEL_SYNC_UPSTREAM_FAILED, "The panel plugin answered success without an account.");
        }

        return new HostedAccountState(account.Status.ToHostedAccountStatus(), account.Domain, account.PackageName, account.IpAddress);
    }

    /// <inheritdoc/>
    public async Task<bool?> HoldsAccountAsync(AccountStateOrder req, CancellationToken ct)
    {
        try
        {
            await GetAccountAsync(req, ct);
            return true;
        }
        catch (DomainRuleException ex)
        {
            return ex.Code == HostpanelErrorCodes.PANEL_ACCOUNT_NOT_FOUND ? false : null;
        }
        catch (PanelPluginCallException)
        {
            // Already logged by the caller with the plugin and the operation.
            return null;
        }
    }

    /// <inheritdoc/>
    /// <exception cref="DomainRuleException">
    /// Thrown with <c>PANEL_OPERATION_NOT_SUPPORTED</c> when the plugin does not declare the package listing or says it cannot list, and
    /// with the panel's refusal code when it refuses.
    /// </exception>
    public async Task<IReadOnlyList<string>> ListPackagesAsync(CancellationToken ct)
    {
        if (!_caller.Declares(_pluginId, PluginCapabilities.ProvisioningPanelPackages))
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PANEL_OPERATION_NOT_SUPPORTED, "The panel plugin does not declare the package listing.");
        }

        var result = await RunOnPanelAsync<IProvisioningPanelPackagesPlugin, ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>>(
            nameof(IProvisioningPanelPackagesPlugin.ListPackagesAsync),
            (plugin, server, token) => plugin.ListPackagesAsync(new PanelListPackagesContext(server), token),
            ct);

        result.Outcome.EnsureDone(result.Reason);
        return (result.Value ?? []).Select(package => package.Name).ToList();
    }

    /// <summary>
    /// Runs one call on the plugin. The server's stored password is read only once the plugin is resolved, available and inside its
    /// time limit, so a plugin that is off, missing or broken never costs a read of it and never sees it.
    /// </summary>
    /// <typeparam name="TContract">The contract the call needs.</typeparam>
    /// <typeparam name="TResult">What the call answers.</typeparam>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="call">The call on the activated plugin, given the connection to put in its context and the token it must honour.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="timeoutSeconds">The least time the call gets, or <see langword="null"/> for the ordinary limit.</param>
    /// <returns>What the plugin answered.</returns>
    private Task<TResult> RunOnPanelAsync<TContract, TResult>(
        string operation,
        Func<TContract, PanelServerConnection, CancellationToken, Task<TResult>> call,
        CancellationToken ct,
        int? timeoutSeconds = null)
        where TContract : class
    {
        return _caller.RunAsync<TContract, TResult>(
            _pluginId, operation, async (plugin, token) => await call(plugin, await _connections.ReadAsync(_server, token), token), ct, timeoutSeconds);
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
        Func<IProvisioningPanelPlugin, PanelServerConnection, CancellationToken, Task<PanelActionResult>> call,
        CancellationToken ct)
    {
        var result = await RunOnPanelAsync(operation, call, ct);
        Finish(result.Outcome, result.Reason, operation, serviceId);
    }

    /// <summary>
    /// Maps one answer onto the port (see <see cref="PanelOutcomeExtensions.EnsureDone"/>) and records an accepted but unfinished
    /// operation. The platform already holds the state the caller wanted and nothing waits on the panel, so
    /// <see cref="PanelOperationOutcome.Pending"/> is success here; only creating an account has follow up state.
    /// </summary>
    /// <param name="outcome">How the plugin answered.</param>
    /// <param name="reason">The refusal reason, when it refused.</param>
    /// <param name="operation">The contract method name, for the log.</param>
    /// <param name="serviceId">The service the operation is for, for the log.</param>
    private void Finish(PanelOperationOutcome outcome, PanelRefusalReason? reason, string operation, int serviceId)
    {
        outcome.EnsureDone(reason);
        if (outcome is PanelOperationOutcome.Pending)
        {
            _logger.LogInformation("{Operation} for service {ServiceId} was accepted by the panel and is still being applied.", operation, serviceId);
        }
    }
}
