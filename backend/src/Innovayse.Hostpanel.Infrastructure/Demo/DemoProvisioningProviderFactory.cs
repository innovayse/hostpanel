using Innovayse.Hostpanel.Application.Admin.Servers.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;
using Innovayse.Hostpanel.Domain.Servers;

namespace Innovayse.Hostpanel.Infrastructure.Demo;

/// <summary>Hands out the demo provisioning provider for any server.</summary>
public sealed class DemoProvisioningProviderFactory : IProvisioningProviderFactory
{
    /// <summary>The one fake provider every server resolves to.</summary>
    private readonly IProvisioningProvider _provider;

    /// <summary>Creates the factory.</summary>
    /// <param name="provider">The one fake provider every server resolves to.</param>
    public DemoProvisioningProviderFactory(IProvisioningProvider provider)
    {
        _provider = provider;
    }

    /// <summary>The demo's fake provider stands in for the <see cref="ServerModules.Sandbox"/> panel the demo servers carry.</summary>
    /// <param name="ct">Unused; the list is known without a call.</param>
    /// <returns>The demo's stand-in module.</returns>
    public Task<IReadOnlyCollection<string>> SupportedModulesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyCollection<string>>(Array.AsReadOnly<string>([ServerModules.Sandbox]));

    /// <inheritdoc/>
    public IProvisioningProvider CreateFor(ServerConnectionDto server) => _provider;
}
