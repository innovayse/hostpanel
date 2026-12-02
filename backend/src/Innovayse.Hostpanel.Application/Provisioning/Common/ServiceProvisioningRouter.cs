using Hostpanel.Sdk.Plugins.Manifest;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Admin.Servers.Common.Enums;
using Innovayse.Hostpanel.Application.Common.Interfaces;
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

    /// <summary>Initializes a new instance of the <see cref="ServiceProvisioningRouter"/> class.</summary>
    /// <param name="resolver">Finds the installed plugin that serves a server module for a capability.</param>
    /// <param name="panels">Creates the provider for a hosting panel.</param>
    /// <param name="virtualServers">Creates the gateway for a virtual server platform.</param>
    public ServiceProvisioningRouter(
        IServerModulePluginResolver resolver, IProvisioningProviderFactory panels, IVirtualServerGatewayFactory virtualServers)
    {
        _resolver = resolver;
        _panels = panels;
        _virtualServers = virtualServers;
    }

    /// <summary>
    /// The server modules an order may be placed on: the panel modules plus the modules of the virtual server plugins that are
    /// switched on and configured, each once.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The module ids a provider or gateway exists for.</returns>
    public async Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct)
    {
        var modules = (await _panels.SupportedModulesAsync(ct)).ToList();
        foreach (var module in await _virtualServers.SupportedModulesAsync(ct))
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
    /// <param name="ct">Cancellation token.</param>
    /// <returns>What the provider or the platform answered.</returns>
    /// <exception cref="Innovayse.Hostpanel.Domain.DomainRuleException">Thrown as <see cref="IProvisioningProvider.ProvisionAsync"/> and <see cref="IVirtualServerGateway.ProvisionAsync"/> document.</exception>
    public Task<ProvisioningResult> ProvisionAsync(
        ServerConnectionDto server, ProvisionAccountOrder order, string? imageId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(order);

        return IsVirtualServer(server)
            ? _virtualServers.CreateFor(server).ProvisionAsync(
                new VirtualServerProvisionOrder(
                    order.ServiceId, order.DomainName, order.Package, imageId ?? VirtualServerProvisionOrder.NoImage, order.Password,
                    order.ClientId, order.ClientEmail, order.ClientName),
                ct)
            : _panels.CreateFor(server).ProvisionAsync(order, ct);
    }

    /// <summary>Suspends the account or virtual server.</summary>
    /// <param name="server">The server it lives on.</param>
    /// <param name="order">The service, the reference and the reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is suspended.</returns>
    public Task SuspendAsync(ServerConnectionDto server, SuspendAccountOrder order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(server);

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

        return IsVirtualServer(server)
            ? _virtualServers.CreateFor(server).UnsuspendAsync(order, ct)
            : _panels.CreateFor(server).UnsuspendAsync(order, ct);
    }

    /// <summary>Permanently removes the account or virtual server.</summary>
    /// <param name="server">The server it lives on.</param>
    /// <param name="order">The service, the reference and the reason.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when it is removed.</returns>
    public Task TerminateAsync(ServerConnectionDto server, TerminateAccountOrder order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(server);

        return IsVirtualServer(server)
            ? _virtualServers.CreateFor(server).TerminateAsync(order, ct)
            : _panels.CreateFor(server).TerminateAsync(order, ct);
    }

    /// <summary>Moves the account to another package, or the virtual server to another plan.</summary>
    /// <param name="server">The server it lives on.</param>
    /// <param name="order">The service, the reference and the name of the new package or plan.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the change is done.</returns>
    public Task ChangePackageAsync(ServerConnectionDto server, ChangeAccountPackageOrder order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(server);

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
}
