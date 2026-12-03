using Innovayse.Hostpanel.Application.Auth.Common;
using Innovayse.Hostpanel.Application.Common.Interfaces;

namespace Innovayse.Hostpanel.Integration.Tests.Auth;

/// <summary>Resolves exactly one sign-in plugin, the given fake.</summary>
/// <param name="plugin">The fake plugin.</param>
public sealed class FakeSignInPluginResolver(FakeSignInPlugin plugin) : ISignInPluginResolver
{
    /// <summary>The one active plugin.</summary>
    private readonly ActiveSignInPlugin _active = new("fake-sign-in", FakeSignInPlugin.Key, "Test provider", false, plugin);

    /// <inheritdoc/>
    public Task<IReadOnlyList<ActiveSignInPlugin>> ResolveAllAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ActiveSignInPlugin>>([_active]);

    /// <inheritdoc/>
    public Task<ActiveSignInPlugin?> ResolveAsync(string providerKey, CancellationToken ct) =>
        Task.FromResult(providerKey == FakeSignInPlugin.Key ? _active : null);
}
