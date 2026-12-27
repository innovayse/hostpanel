using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Errors;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain;
using Innovayse.Hostpanel.Domain.Provisioning;

namespace Innovayse.Hostpanel.Application.Provisioning.Common;

/// <summary>
/// The one place that decides whether a provisioned service is driven as a hosting account on a control panel
/// (<see cref="IProvisioningProvider"/>) or as a virtual server on a platform (<see cref="IVirtualServerGateway"/>), and sends the
/// lifecycle calls (create, suspend, unsuspend, terminate, change plan) to the right one. The decision reads the capability of the
/// plugin that serves the server's module, never the module's name: a module an installed virtual server plugin serves, and no panel
/// plugin does, is a virtual server module; every other module keeps the panel path unchanged.
/// </summary>
public sealed class ServiceProvisioningRouter
{
    /// <summary>Finds the installed plugin that serves a server module for a capability.</summary>
    private readonly IServerModulePluginResolver _resolver;

    /// <summary>Creates the provider for a hosting panel.</summary>
    private readonly IProvisioningProviderFactory _panels;

    /// <summary>Creates the gateway for a virtual server platform.</summary>
    private readonly IVirtualServerGatewayFactory _virtualServers;

    /// <summary>Creates the gateway for a licence vendor's reseller account.</summary>
    private readonly ILicenceGatewayFactory _licences;

    /// <summary>Initializes a new instance of the <see cref="ServiceProvisioningRouter"/> class.</summary>
    /// <param name="resolver">Finds the installed plugin that serves a server module for a capability.</param>
    /// <param name="panels">Creates the provider for a hosting panel.</param>
    /// <param name="virtualServers">Creates the gateway for a virtual server platform.</param>
    /// <param name="licences">Creates the gateway for a licence vendor's reseller account.</param>
    public ServiceProvisioningRouter(
        IServerModulePluginResolver resolver,
        IProvisioningProviderFactory panels,
        IVirtualServerGatewayFactory virtualServers,
        ILicenceGatewayFactory licences)
    {
        _resolver = resolver;
        _panels = panels;
        _virtualServers = virtualServers;
        _licences = licences;
    }

    /// <summary>
    /// The server modules an order may be placed on: the panel modules plus the modules of the virtual server and licence plugins that are
    /// switched on and configured, each once.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The module ids a provider or gateway exists for.</returns>
    public async Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct)
    {
        var modules = (await _panels.SupportedModulesAsync(ct)).ToList();
        foreach (var module in (await _virtualServers.SupportedModulesAsync(ct)).Concat(await _licences.SupportedModulesAsync(ct)))
        {
            if (!modules.Any(known => string.Equals(known, module, StringComparison.OrdinalIgnoreCase)))
            {
                modules.Add(module);
            }
        }

        return modules;
    }

    /// <summary>Creates the account or virtual server a pending service stands for.</summary>
    /// <param name="server">The server the service is placed on.</param>
    /// <param name="order">The service's hosting details; on a virtual server platform the domain is the server's name and the password its root password.</param>
    /// <param name="imageId">The image the product names for a virtual server, or <see langword="null"/> when it names none; a hosting panel ignores it.</param>
    /// <param name="locationId">The location the service's virtual server is created in, or <see langword="null"/> for the platform's default; a hosting panel ignores it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the provider or the platform answered.</returns>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">Thrown as <see cref="IProvisioningProvider.ProvisionAsync"/> and <see cref="IVirtualServerGateway.ProvisionAsync"/> document.</exception>
    public Task<ProvisioningResult> ProvisionAsync(
        ServerConnectionDto server, ProvisionAccountOrder order, string? imageId, string? locationId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(order);

        if (!IsVirtualServer(server))
        {
            return _panels.CreateFor(server).ProvisionAsync(order, ct);
        }

        // A platform that needs a key never gets a create without one: this is the last gate before the call, so no caller can skip it.
        if (RequiresSshKey(server) && string.IsNullOrWhiteSpace(order.SshPublicKey))
        {
            throw new DomainRuleException(
                HostpanelErrorCodes.PRODUCT_SSH_KEY_REQUIRED, "The virtual server platform creates a server only with an SSH public key.");
        }

        return _virtualServers.CreateFor(server).ProvisionAsync(
            new VirtualServerProvisionOrder(
                order.ServiceId, order.DomainName, order.Package, imageId ?? VirtualServerProvisionOrder.NoImage, order.Password,
                order.ClientId, order.ClientEmail, order.ClientName)
            {
                LocationId = locationId,
                SshPublicKey = string.IsNullOrWhiteSpace(order.SshPublicKey) ? null : order.SshPublicKey,
            },
            ct);
    }

    /// <summary>
    /// Asks a hosting panel whether it already holds an account under a user name; see <see cref="IProvisioningProvider.HoldsAccountAsync"/>.
    /// </summary>
    /// <param name="server">The panel's server; never a virtual server platform, which has no user names.</param>
    /// <param name="order">The service and the user name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether it holds one; <see langword="null"/> when it cannot tell.</returns>
    public Task<bool?> HoldsAccountAsync(ServerConnectionDto server, AccountStateOrder order, CancellationToken ct) =>
        _panels.CreateFor(server).HoldsAccountAsync(order, ct);

    /// <summary>Sets the password of an account on a hosting panel.</summary>
    /// <param name="server">The panel's server.</param>
    /// <param name="order">The service, the account reference and the password.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the password is set.</returns>
    public Task SetPanelPasswordAsync(ServerConnectionDto server, ChangeAccountPasswordOrder order, CancellationToken ct) =>
        _panels.CreateFor(server).ChangePasswordAsync(order, ct);

    /// <summary>Suspends the account or virtual server.</summary>
    /// <param name="server">The server it lives on.</param>
    /// <param name="order">The service, the reference and the reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is suspended.</returns>
    public Task SuspendAsync(ServerConnectionDto server, SuspendAccountOrder order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(server);

        // A certificate is not an account: the authority has nothing to suspend, resume or resize, and the certificate's own
        // handler cancels or revokes it when the service is terminated.
        if (IsCertificate(server))
        {
            return Task.CompletedTask;
        }

        if (IsLicence(server))
        {
            return _licences.CreateFor(server).SuspendAsync(order, ct);
        }

        return IsVirtualServer(server)
            ? _virtualServers.CreateFor(server).SuspendAsync(order, ct)
            : _panels.CreateFor(server).SuspendAsync(order, ct);
    }

    /// <summary>Re-activates the account or virtual server.</summary>
    /// <param name="server">The server it lives on.</param>
    /// <param name="order">The service and the reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is active again.</returns>
    public Task UnsuspendAsync(ServerConnectionDto server, UnsuspendAccountOrder order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(server);

        // A certificate is not an account: the authority has nothing to suspend, resume or resize, and the certificate's own
        // handler cancels or revokes it when the service is terminated.
        if (IsCertificate(server))
        {
            return Task.CompletedTask;
        }

        if (IsLicence(server))
        {
            return _licences.CreateFor(server).UnsuspendAsync(order, ct);
        }

        return IsVirtualServer(server)
            ? _virtualServers.CreateFor(server).UnsuspendAsync(order, ct)
            : _panels.CreateFor(server).UnsuspendAsync(order, ct);
    }

    /// <summary>
    /// Permanently removes the account or virtual server. A virtual server platform that removes the server later answers the date,
    /// which the caller records; every other provider has removed the account when the call returns.
    /// </summary>
    /// <param name="server">The server it lives on.</param>
    /// <param name="order">The service, the reference and the reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>When the platform removes the virtual server, or no date when the account is removed.</returns>
    public async Task<AccountTermination> TerminateAsync(ServerConnectionDto server, TerminateAccountOrder order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(server);

        // A certificate is not an account: the authority has nothing to suspend, resume or resize, and the certificate's own
        // handler cancels or revokes it when the service is terminated.
        if (IsCertificate(server))
        {
            return AccountTermination.Removed;
        }

        if (IsLicence(server))
        {
            await _licences.CreateFor(server).CancelAsync(order, ct);
            return AccountTermination.Removed;
        }

        if (IsVirtualServer(server))
        {
            return await _virtualServers.CreateFor(server).TerminateAsync(order, ct);
        }

        await _panels.CreateFor(server).TerminateAsync(order, ct);
        return AccountTermination.Removed;
    }

    /// <summary>Moves the account to another package, or the virtual server to another plan.</summary>
    /// <param name="server">The server it lives on.</param>
    /// <param name="order">The service, the reference and the name of the new package or plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the change is done.</returns>
    public Task ChangePackageAsync(ServerConnectionDto server, ChangeAccountPackageOrder order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(server);

        // A certificate is not an account: the authority has nothing to suspend, resume or resize, and the certificate's own
        // handler cancels or revokes it when the service is terminated.
        if (IsCertificate(server))
        {
            return Task.CompletedTask;
        }

        return IsVirtualServer(server)
            ? _virtualServers.CreateFor(server).ChangePlanAsync(order, ct)
            : _panels.CreateFor(server).ChangePackageAsync(order, ct);
    }

    /// <summary>
    /// Tells whether the server's module is served by a virtual server plugin. A panel plugin that serves the same module wins, so a
    /// module that already works is never taken over by a second kind of plugin; a conflict between virtual server plugins is not
    /// decided here, the gateway factory refuses it.
    /// </summary>
    /// <param name="server">The server the call is for.</param>
    /// <returns><see langword="true"/> when the call goes to the virtual server gateway.</returns>
    public bool IsVirtualServer(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        return _resolver.Find(server.Module, PluginCapabilities.ProvisioningPanel).Outcome is ServerModulePluginOutcome.NotServed
            && _resolver.Find(server.Module, PluginCapabilities.VirtualServer).Outcome is not ServerModulePluginOutcome.NotServed;
    }

    /// <summary>
    /// Tells whether the server is a certificate authority account: its module is served by a certificate plugin and by no panel or
    /// virtual server plugin, so a module that already works is never taken over.
    /// </summary>
    /// <param name="server">The server the call is for.</param>
    /// <returns><see langword="true"/> when the server is an authority account.</returns>
    public bool IsCertificate(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        return _resolver.Find(server.Module, PluginCapabilities.ProvisioningPanel).Outcome is ServerModulePluginOutcome.NotServed
            && _resolver.Find(server.Module, PluginCapabilities.VirtualServer).Outcome is ServerModulePluginOutcome.NotServed
            && _resolver.Find(server.Module, PluginCapabilities.Certificate).Outcome is not ServerModulePluginOutcome.NotServed;
    }

    /// <summary>
    /// Tells whether the server's module is served by a licence provider plugin. A panel plugin or a virtual server plugin that serves
    /// the same module wins, so a module that already works is never taken over by a licence plugin.
    /// </summary>
    /// <param name="server">The server the call is for.</param>
    /// <returns><see langword="true"/> when the call goes to the licence gateway.</returns>
    public bool IsLicence(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        return _resolver.Find(server.Module, PluginCapabilities.ProvisioningPanel).Outcome is ServerModulePluginOutcome.NotServed
            && _resolver.Find(server.Module, PluginCapabilities.VirtualServer).Outcome is ServerModulePluginOutcome.NotServed
            && _resolver.Find(server.Module, PluginCapabilities.Licence).Outcome is not ServerModulePluginOutcome.NotServed;
    }

    /// <summary>
    /// Tells whether the virtual server plugin that serves the server's module declares that it creates a server only with an SSH
    /// public key. A module nobody serves, or two plugins serve, requires none.
    /// </summary>
    /// <param name="server">The server the question is about.</param>
    /// <returns><see langword="true"/> when exactly one installed plugin serves the module and declares the capability.</returns>
    public bool RequiresSshKey(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        return IsVirtualServer(server)
            && _resolver.Find(server.Module, PluginCapabilities.VirtualServerSshKeyRequired).Outcome is ServerModulePluginOutcome.Served;
    }

    /// <summary>
    /// Tells whether the virtual server plugin that serves the server's module declares the web console capability. Only a plugin that
    /// declares it is asked for a console; a module nobody serves, or two plugins serve, has none.
    /// </summary>
    /// <param name="server">The server the question is about.</param>
    /// <returns><see langword="true"/> when exactly one installed plugin serves the module and declares the console capability.</returns>
    public bool SupportsConsole(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        return _resolver.Find(server.Module, PluginCapabilities.VirtualServerConsole).Outcome is ServerModulePluginOutcome.Served;
    }

    /// <summary>
    /// Tells whether the virtual server plugin that serves the server's module declares the force power off capability. A module nobody
    /// serves, or two plugins serve, has none.
    /// </summary>
    /// <param name="server">The server the question is about.</param>
    /// <returns><see langword="true"/> when exactly one installed plugin serves the module and declares the capability.</returns>
    public bool SupportsForcePowerOff(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        return _resolver.Find(server.Module, PluginCapabilities.VirtualServerPowerOff).Outcome is ServerModulePluginOutcome.Served;
    }
}
