using Innovayse.Hostpanel.Application.Billing.Common;

namespace Innovayse.Hostpanel.Application.Common.Interfaces;

/// <summary>
/// Resolves the accounting sync plugins an admin has switched on: every loaded plugin, of any type, whose manifest declares
/// the <c>accountingSync</c> capability and whose class implements <c>IAccountingSyncPlugin</c>. Implemented in
/// Infrastructure, the same way <see cref="IFulfilmentPluginResolver"/> is.
/// </summary>
public interface IAccountingSyncPluginResolver
{
    /// <summary>Resolves all enabled accounting sync plugins; every one of them hears about every billing document change.</summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// One entry per such plugin that is enabled and has every required setting, in plugin id order; empty when none is.
    /// A plugin that is disabled, misconfigured or does not keep the contract is left out.
    /// </returns>
    public Task<IReadOnlyList<ActiveAccountingSyncPlugin>> ResolveAllAsync(CancellationToken ct);

    /// <summary>
    /// Tells whether one plugin is an enabled accounting sync plugin, without building it: loaded, declaring the capability,
    /// implementing the contract, enabled and fully configured.
    /// </summary>
    /// <param name="pluginId">The plugin id from its manifest.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><see langword="true"/> when the plugin would be in <see cref="ResolveAllAsync"/>.</returns>
    public Task<bool> IsActiveAsync(string pluginId, CancellationToken ct);

    /// <summary>
    /// Lists the ids of the enabled accounting sync plugins without building any of them, so no plugin code runs: the same
    /// gates as <see cref="IsActiveAsync"/>, for every plugin that declares the capability. The answer is kept for the rest
    /// of the scope, since a scope that saves several billing documents asks once per save.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The ids of the plugins <see cref="ResolveAllAsync"/> would return, in plugin id order.</returns>
    public Task<IReadOnlyList<string>> ListActiveIdsAsync(CancellationToken ct);
}
