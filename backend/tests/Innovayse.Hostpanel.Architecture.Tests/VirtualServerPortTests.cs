using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Infrastructure.Provisioning;

namespace Innovayse.Hostpanel.Architecture.Tests;

/// <summary>
/// A virtual server plugin is reached through the host's own virtual server port: only the plugin adapters name the SDK's
/// <c>Hostpanel.Sdk.Plugins.VirtualServers</c> namespace, so the Domain, Application and API layers never know a plugin drives the
/// platform and no SDK type leaks into a use case.
/// </summary>
public sealed class VirtualServerPortTests
{
    /// <summary>The SDK namespace of the virtual server contracts and their value types.</summary>
    private const string SdkNamespace = "Hostpanel.Sdk.Plugins.VirtualServers";

    /// <summary>The namespaces whose types may name the contract: the plugin runtime and the provisioning adapters built on it.</summary>
    private static readonly string[] AllowedNamespaces =
    [
        "Innovayse.Hostpanel.Infrastructure.Plugins",
        "Innovayse.Hostpanel.Infrastructure.Provisioning",
    ];

    /// <summary>The Application layer (ports, handlers, the router), Domain, Shared and API never name a type of the SDK's virtual server namespace.</summary>
    [Fact]
    public void ApplicationAndOtherInnerLayers_NameNoSdkVirtualServerType()
    {
        var offenders = new[] { Layers.SharedKernel, Layers.Domain, Layers.Shared, Layers.Application, Layers.Api }
            .SelectMany(Layers.AuthoredTypesOf)
            .Where(type => NamesVirtualServerType(type))
            .Select(type => type.FullName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        offenders.Should().BeEmpty("a virtual server plugin is reached through IVirtualServerGateway, whose values are host types");
    }

    /// <summary>
    /// No type outside <c>Infrastructure/Plugins</c> and <c>Infrastructure/Provisioning</c> names a virtual server contract type in a
    /// signature or calls one of its methods.
    /// </summary>
    [Fact]
    public void OnlyThePluginAdapters_NameASdkVirtualServerType()
    {
        var offenders = Layers.AuthoredTypesOf(Layers.Infrastructure)
            .Where(type => !AllowedNamespaces.Any(allowed => type.Namespace?.StartsWith(allowed, StringComparison.Ordinal) == true))
            .Where(type => NamesVirtualServerType(type))
            .Select(type => type.FullName)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        offenders.Should().BeEmpty("only the plugin adapters in Infrastructure/Plugins and Infrastructure/Provisioning name the contract");
    }

    /// <summary>The adapter a handler gets for a virtual server module implements the host's port, and the scan sees the SDK namespace at all.</summary>
    [Fact]
    public void TheGateway_IsAnIVirtualServerGateway_AndTheScanFindsTheContract()
    {
        typeof(IVirtualServerGateway).IsAssignableFrom(typeof(PanelPluginVirtualServerGateway)).Should().BeTrue();
        typeof(IVirtualServerGatewayFactory).IsAssignableFrom(typeof(VirtualServerGatewayFactory)).Should().BeTrue();
        NamesVirtualServerType(typeof(PanelPluginVirtualServerGateway)).Should().BeTrue("the adapter names the contract, so the scan can see it");
        typeof(IVirtualServerPlugin).Namespace.Should().Be(SdkNamespace);
    }

    /// <summary>The virtual server ports are ports: in <c>Common/Interfaces</c>, with an Infrastructure adapter.</summary>
    [Fact]
    public void TheVirtualServerPorts_AreRegisteredPorts()
    {
        PortPlacementTests.Ports().Should().Contain(typeof(IVirtualServerGateway)).And.Contain(typeof(IVirtualServerGatewayFactory));
    }

    /// <summary>Tells whether a type names a virtual server SDK type in a signature or calls a method declared on one.</summary>
    /// <param name="type">The type to scan.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    private static bool NamesVirtualServerType(Type type)
    {
        return TypeSignatures.TypesNamedBy(type).Any(IsVirtualServerType)
            || MethodBodyReader.CallsMadeBy(type).Any(call => call.DeclaringType is { } declaring && IsVirtualServerType(declaring));
    }

    /// <summary>Tells whether a type is one of the SDK's virtual server types.</summary>
    /// <param name="type">The type.</param>
    /// <returns><see langword="true"/> for a type in <c>Hostpanel.Sdk.Plugins.VirtualServers</c>.</returns>
    private static bool IsVirtualServerType(Type type)
    {
        return string.Equals(type.Namespace, SdkNamespace, StringComparison.Ordinal);
    }
}
