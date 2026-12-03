using System.Collections.Concurrent;
using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Integration.Tests.Fixtures;

/// <summary>
/// An <see cref="IVirtualServerGatewayFactory"/> that hands back the <see cref="FakeVirtualServerGateway"/> a test registered under the
/// name of the server asked for, so one host serves every test of a class and each test still scripts and reads back its own gateway.
/// </summary>
public sealed class FakeVirtualServerGatewayFactory : IVirtualServerGatewayFactory
{
    /// <summary>The gateways of the running tests, by server name.</summary>
    private static readonly ConcurrentDictionary<string, FakeVirtualServerGateway> Gateways = new(StringComparer.Ordinal);

    /// <summary>Registers the gateway a test's server resolves to.</summary>
    /// <param name="serverName">The test's unique server name.</param>
    /// <param name="gateway">The gateway the server resolves to.</param>
    public static void Register(string serverName, FakeVirtualServerGateway gateway)
    {
        Gateways[serverName] = gateway;
    }

    /// <summary>The modules the fake serves, so an order may be placed on them.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The fake virtual server modules.</returns>
    public Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct)
    {
        return Task.FromResult<IReadOnlyCollection<string>>([FakeVirtualServerModules.Plain, FakeVirtualServerModules.WithConsole, FakeVirtualServerModules.SshKeyRequired, FakeVirtualServerModules.WithForcePowerOff]);
    }

    /// <inheritdoc/>
    public IVirtualServerGateway CreateFor(ServerConnectionDto server)
    {
        ArgumentNullException.ThrowIfNull(server);

        return Gateways[server.Name];
    }
}
