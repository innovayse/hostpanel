using Hostpanel.Sdk.Plugins.Certificates;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Infrastructure.Provisioning;

namespace Innovayse.Hostpanel.Architecture.Tests;

/// <summary>The certificate plugin contract is reached only through <see cref="ICertificateGateway"/>, like the virtual server one.</summary>
public sealed class CertificatePortTests
{
    /// <summary>The SDK namespace of the contract.</summary>
    private const string SdkNamespace = "Hostpanel.Sdk.Plugins.Certificates";

    /// <summary>The Infrastructure namespaces that may name the contract.</summary>
    private static readonly string[] AllowedNamespaces =
    [
        "Innovayse.Hostpanel.Infrastructure.Plugins",
        "Innovayse.Hostpanel.Infrastructure.Provisioning",
    ];

    /// <summary>No inner layer names an SDK certificate type.</summary>
    [Fact]
    public void InnerLayers_NameNoSdkCertificateType()
    {
        var offenders = new[] { Layers.SharedKernel, Layers.Domain, Layers.Shared, Layers.Application, Layers.Api }
            .SelectMany(Layers.AuthoredTypesOf)
            .Where(NamesCertificateType)
            .Select(type => type.FullName)
            .ToList();

        offenders.Should().BeEmpty("a certificate plugin is reached through ICertificateGateway, whose values are host types");
    }

    /// <summary>Only the plugin adapters name the contract in Infrastructure.</summary>
    [Fact]
    public void OnlyThePluginAdapters_NameTheContract()
    {
        var offenders = Layers.AuthoredTypesOf(Layers.Infrastructure)
            .Where(type => !AllowedNamespaces.Any(allowed => type.Namespace?.StartsWith(allowed, StringComparison.Ordinal) == true))
            .Where(NamesCertificateType)
            .Select(type => type.FullName)
            .ToList();

        offenders.Should().BeEmpty();
    }

    /// <summary>The adapters implement the ports, and the ports are registered ports.</summary>
    [Fact]
    public void Adapters_ImplementThePorts()
    {
        typeof(ICertificateGateway).IsAssignableFrom(typeof(PanelPluginCertificateGateway)).Should().BeTrue();
        typeof(ICertificateGatewayFactory).IsAssignableFrom(typeof(CertificateGatewayFactory)).Should().BeTrue();
        NamesCertificateType(typeof(PanelPluginCertificateGateway)).Should().BeTrue();
        typeof(IProvisioningCertificatePlugin).Namespace.Should().Be(SdkNamespace);
        PortPlacementTests.Ports().Should().Contain(typeof(ICertificateGateway)).And.Contain(typeof(ICertificateGatewayFactory));
    }

    /// <summary>Tells whether a type names the contract in a signature or a call.</summary>
    /// <param name="type">The type.</param>
    /// <returns><see langword="true"/> when it does.</returns>
    private static bool NamesCertificateType(Type type)
    {
        return TypeSignatures.TypesNamedBy(type).Any(IsCertificateType)
            || MethodBodyReader.CallsMadeBy(type).Any(call => call.DeclaringType is { } declaring && IsCertificateType(declaring));
    }

    /// <summary>Tells whether a type is in the contract's namespace.</summary>
    /// <param name="type">The type.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    private static bool IsCertificateType(Type type) => string.Equals(type.Namespace, SdkNamespace, StringComparison.Ordinal);
}
