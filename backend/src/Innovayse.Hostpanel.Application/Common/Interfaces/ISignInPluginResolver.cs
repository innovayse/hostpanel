using Innovayse.Hostpanel.Application.Auth.Common;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Resolves the sign-in plugins an admin has switched on: every loaded plugin whose manifest declares the <c>signIn</c>
/// capability, whose class implements <c>ISignInPlugin</c>, whose settings are complete and which reports itself
/// configured. Keyed by the plugin's provider key; two plugins that claim one key are both refused, like any other
/// capability conflict. Implemented in Infrastructure.
/// </summary>
public interface ISignInPluginResolver
{
    /// <summary>Resolves every usable sign-in plugin.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>One entry per usable plugin, ordered by provider key; empty when none is.</returns>
    public Task<IReadOnlyList<ActiveSignInPlugin>> ResolveAllAsync(CancellationToken ct);

    /// <summary>Resolves the usable sign-in plugin of one provider key.</summary>
    /// <param name="providerKey">The provider key from the route.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The plugin, or <see langword="null"/> when no usable plugin answers to the key.</returns>
    public Task<ActiveSignInPlugin?> ResolveAsync(string providerKey, CancellationToken ct);
}
